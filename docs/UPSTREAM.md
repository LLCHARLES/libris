# 上游同步 / Upstream sync

Libris源于 LibrarySearch，并持续跟随其上游更新。

- 上游仓库：https://github.com/a1659746547/LibrarySearch
- 本仓库：LLCHARLES/libris（上游 LibrarySearch 的 GitHub fork）

## Fork 关系

本仓库是上游 LibrarySearch 的 GitHub fork，仓库页显示 forked from a1659746547/LibrarySearch，可用一键 Sync 同步，也可本地合并。本地远程约定：

- `origin` → LLCHARLES/libris（本仓库，推送目标）
- `upstream` → a1659746547/LibrarySearch（上游，只拉取合并，不推送）

克隆后如缺 `upstream`，补加：

```bash
git remote add upstream https://github.com/a1659746547/LibrarySearch.git
```

## 当前上游基线

- 已合并上游版本：**v1.1.9**（上游提交 `4857c4c`，Release LibrarySearch 1.1.9）。
- 说明：2026-12-12 合并上游 v1.1.9 时内容以单个提交 `d09a2c4` 并入（与真正合并提交的树逐文件一致，已核对），v0.1 时补记了上游祖先关系，此后 `git merge upstream/main` 即为常规三方合并。

## 同步步骤

```bash
git fetch upstream
git log --oneline HEAD..upstream/main   # 先看上游新了什么
git merge upstream/main
```

冲突处理原则：

1. **保留 Libris 的本地功能**：改名与版本号、采纳修改/自动采纳、工程总库、中文搜索与详情、符号/封装/3D 预览、命名规则、UI 主题与设置、符号外观与层序等，不被上游覆盖回退。
2. **吸收上游修复**：转换器、宿主适配、安装器、去 3D 标志与 3D 对齐等上游改进尽量全量吸收；与本地改动重叠处手工合并两边意图，不整文件选边。
3. **Libris 标识不动**：插件注册名 `Libris`、缓存与工程总库路径（`Documents\Libris`、工程 `Libraries\Libris`）保持 Libris 口径，不被上游 LibrarySearch 命名覆盖；仅内部程序集与宿主 DLL 文件名保留 LibrarySearch 标识（冻结宿主适配 ABI）。
4. 合并后更新本文件的基线版本与提交号。
5. 跑全部回归与成品包校验（`tools/verify_package.py` 对成品 zip 真跑），CI 全绿后再发版；发版前实机验证搜索、预览、放置、采纳修改、设置。

## 致谢

感谢 LibrarySearch 作者 a1659746547 / KUN 及贡献者。完整来源与许可证见 [SOURCE_ORIGINS.md](../SOURCE_ORIGINS.md) 与 [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md)。
