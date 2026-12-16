#!/usr/bin/env python3
"""成品安装包校验：等价复刻 Installer.Common.ps1 的
Assert-LibrarySearchPayload + Get-LibrarySearchHostManifest 全部哈希检查。

用法:
  python tools/verify_package.py <LibrarySearch-x.y.z.zip>   # 校验成品 zip
  python tools/verify_package.py --repo [仓库根]              # 校验 targets 源哈希与 plugin/src 一致

local.32 教训：包内 src 是旧版、targets 已更新，安装器报
"Shared source changed since compilation"。打包后必须对成品 zip 跑本脚本，
全过才发布；只验源码树不算。
"""
import hashlib
import json
import re
import sys
import zipfile
from pathlib import Path

# Windows CI 控制台默认 cp1252，中文输出会 UnicodeEncodeError。
if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")

EXPECTED_SOURCES = [
    r"src\LibraryStore.cs", r"src\UnifiedLibrary.cs", r"src\HostLibraryRefresh.cs",
    r"src\PortableJson.cs", r"src\LibraryPanel.cs", r"src\ResultScrollBar.cs",
    r"src\Diagnostics.cs", r"src\ModelSearch.cs", r"src\PreviewPane.cs",
    r"src\WebPreviewPane.cs", r"src\InlineSearch.cs", r"src\SettingsPage.cs",
    r"src\PanelPages.cs", r"src\Updates.cs", r"src\UiTheme.cs", r"src\ThemePage.cs",
    r"src\ToolbarLayout.cs", r"src\ToolbarPage.cs", r"src\PartStatus.cs",
    r"src\PanelLayout.cs",
]


def sha(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest().upper()


class Payload:
    """统一读取 zip 内或目录下的 payload 文件，路径用反斜杠口径。"""

    def __init__(self, zip_path=None, root=None):
        self.zip = zipfile.ZipFile(zip_path) if zip_path else None
        self.root = Path(root) if root else None
        self.prefix = ""
        if self.zip:
            names = [n for n in self.zip.namelist() if not n.endswith("/")]
            roots = {n.split("/")[0] for n in names}
            if len(roots) != 1:
                raise SystemExit(f"zip 顶层目录不唯一: {roots}")
            self.prefix = roots.pop() + "/"
            self.names = {n[len(self.prefix):].replace("/", "\\") for n in names}

    def read(self, rel_backslash):
        rel = rel_backslash.replace("\\", "/")
        if self.zip:
            try:
                return self.zip.read(self.prefix + rel)
            except KeyError:
                return None
        p = self.root / rel
        return p.read_bytes() if p.is_file() else None

    def check_hash(self, rel, expected, what):
        data = self.read(rel)
        if data is None:
            raise SystemExit(f"缺失文件 ({what}): {rel}")
        if sha(data) != expected.upper():
            raise SystemExit(f"哈希不一致 ({what}): {rel}")


def check_manifest(payload: Payload, version: str):
    raw = payload.read(r"hosts\targets.json")
    if raw is None:
        raise SystemExit("缺少 hosts\\targets.json")
    m = json.loads(raw)
    if m["SchemaVersion"] not in (1, 2) or m["PluginVersion"] != version or m["Architecture"] != "x64":
        raise SystemExit("Host manifest does not match this release")
    binding = version
    proof = None
    if m["SchemaVersion"] == 2:
        binding = m["CoreBindingVersion"]
        payload.check_hash(r"hosts\compatibility.json", m["CompatibilityProofSHA256"], "ABI proof")
        proof = json.loads(payload.read(r"hosts\compatibility.json"))
        if (proof["SchemaVersion"] != 1 or proof["PluginVersion"] != version
                or proof["CoreBindingVersion"] != binding
                or proof["BuildMode"] != "unchanged-sdk-adapters-new-abi-compatible-cores"):
            raise SystemExit("Invalid adapter ABI report")
    if m["CorePath"] != f"shared\\LibrarySearch.Core-{binding}.dll":
        raise SystemExit("Invalid shared assembly path")
    payload.check_hash(m["CorePath"], m["CoreSHA256"], "Shared core is missing or changed")
    sources = m["CoreSources"]
    if len(sources) != len(EXPECTED_SOURCES) or {s["Path"] for s in sources} != set(EXPECTED_SOURCES):
        raise SystemExit("Shared source metadata is incomplete")
    for entry in sources:
        payload.check_hash(entry["Path"], entry["SHA256"],
                           "Shared source changed since compilation")
    if not m["Targets"]:
        raise SystemExit("No compiled AD hosts are available")
    for t in m["Targets"]:
        runtime = t.get("ManagedRuntime") or "netfx48"
        suffix = "AD" + str(t["AdMajor"]) + ("-net10" if runtime == "net10windows" else "")
        host_version = t["HostComponentVersion"] if m["SchemaVersion"] == 2 else version
        if t["Dll"] != f"hosts\\{suffix}\\LibrarySearch-{host_version}-{suffix}.dll" \
                or t["Registration"] != f"hosts\\{suffix}\\Libris.ins":
            raise SystemExit("Host payload paths do not match AD major")
        selected = m
        if runtime != "netfx48":
            matches = [r for r in m["RuntimeCores"] if r["ManagedRuntime"] == runtime]
            if len(matches) != 1:
                raise SystemExit("Missing runtime core")
            selected = matches[0]
            num = runtime.replace("net", "").replace("windows", "")
            if selected["CorePath"] != f"shared\\LibrarySearch.Core-{binding}-net{num}.dll":
                raise SystemExit("Invalid runtime core path")
            payload.check_hash(selected["CorePath"], selected["CoreSHA256"], "Runtime core")
            if selected["CoreSources"] != m["CoreSources"]:
                raise SystemExit("Runtime core sources do not match")
        if t["CoreSHA256"] != selected["CoreSHA256"]:
            raise SystemExit(f"AD{t['AdMajor']} host was built with another runtime core")
        if proof is not None:
            matches = [p for p in proof["Targets"]
                       if p["AdMajor"] == t["AdMajor"]
                       and (p.get("ManagedRuntime") or "netfx48") == runtime]
            if len(matches) != 1 or matches[0]["HostPath"] != t["Dll"] \
                    or matches[0]["HostSHA256"] != t["DllSHA256"] \
                    or matches[0]["CorePath"] != selected["CorePath"] \
                    or matches[0]["CoreSHA256"] != selected["CoreSHA256"] \
                    or len(matches[0].get("CheckedMembers", [])) < 15:
                raise SystemExit("Adapter and core do not match their ABI verification")
        payload.check_hash(t["Dll"], t["DllSHA256"], "Host payload")
        payload.check_hash(t["Registration"], t["RegistrationSHA256"], "Host payload")
        payload.check_hash(t["HostSource"], t["HostSourceSHA256"], "Host source")
        reg = payload.read(t["Registration"]).decode("utf-8", "replace")
        dll_name = t["Dll"].split("\\")[-1]
        if not re.search(r"(?m)^\s*EditorName\s*=\s*'Libris'\s*$", reg) \
                or not re.search(r"(?m)^\s*EditorExePath\s*=\s*'" + re.escape(dll_name) + r"'\s*$", reg):
            raise SystemExit("Registration does not identify the selected host DLL")
    return m


def check_zip(zip_path):
    payload = Payload(zip_path=zip_path)
    release = payload.read("Release.psd1").decode("utf-8-sig")
    version = re.search(r"Version\s*=\s*'([^']+)'", release).group(1)
    raw = payload.read("SHA256SUMS.json")
    if raw is None:
        raise SystemExit("安装包缺少 SHA256SUMS.json")
    entries = json.loads(raw)
    if len(entries) < 5:
        raise SystemExit("安装包校验清单不完整")
    seen = set()
    for entry in entries:
        path = entry["Path"]
        if "/" in path:
            raise SystemExit(f"清单路径必须是反斜杠: {path}")
        if path in seen:
            raise SystemExit(f"Duplicate payload checksum path: {path}")
        seen.add(path)
        payload.check_hash(path, entry["SHA256"], "安装包文件缺失或校验失败")
    hosts = check_manifest(payload, version)
    required = ["Release.psd1", r"hosts\targets.json", r"online\bin\easyeda2altium.exe",
                r"online\bin\footprint-repair.exe", "docs\\使用指南.html", r"ui\index.html",
                r"online\bin\webview2\WebView2Loader.dll",
                r"online\bin\webview2\net462\Microsoft.Web.WebView2.Core.dll",
                r"online\bin\webview2\net462\Microsoft.Web.WebView2.WinForms.dll",
                r"online\bin\webview2\netcore\Microsoft.Web.WebView2.Core.dll",
                r"online\bin\webview2\netcore\Microsoft.Web.WebView2.WinForms.dll",
                hosts["CorePath"]]
    for t in hosts["Targets"]:
        required += [t["Dll"], t["Registration"], t["HostSource"]]
    for r in hosts["RuntimeCores"]:
        required.append(r["CorePath"])
    for s in hosts["CoreSources"]:
        required.append(s["Path"])
    for path in required:
        if path not in seen:
            raise SystemExit(f"校验清单缺少必要文件：{path}")
    print(f"成品包校验通过: {zip_path} 版本 {version}，清单 {len(entries)} 条，"
          f"宿主 {len(hosts['Targets'])} 个，核心源 {len(hosts['CoreSources'])} 个哈希全对。")


def check_repo(root):
    plugin = Path(root) / "plugin"
    release = (plugin / "Release.psd1").read_text(encoding="utf-8-sig")
    version = re.search(r"Version\s*=\s*'([^']+)'", release).group(1)
    m = json.loads((plugin / "hosts" / "targets.json").read_text(encoding="utf-8"))
    payload = Payload(root=plugin)
    for entry in m["CoreSources"]:
        payload.check_hash(entry["Path"], entry["SHA256"],
                           "targets 源哈希与 plugin/src 不一致，须重编核心并同步清单")
    for r in m["RuntimeCores"]:
        if r["CoreSources"] != m["CoreSources"]:
            raise SystemExit("RuntimeCores 源清单与主清单不一致")
    proof = plugin / "hosts" / "compatibility.json"
    if sha(proof.read_bytes()) != m["CompatibilityProofSHA256"]:
        raise SystemExit("compatibility proof 哈希不一致")
    print(f"仓库清单校验通过: 版本 {version}，核心源 {len(m['CoreSources'])} 个哈希与 src 一致。")


if __name__ == "__main__":
    args = sys.argv[1:]
    if args and args[0] == "--repo":
        check_repo(args[1] if len(args) > 1 else ".")
    elif len(args) == 1:
        check_zip(args[0])
    else:
        raise SystemExit(__doc__)
