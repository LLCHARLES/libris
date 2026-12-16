# Libris 插件源码

Libris 源于开源项目 LibrarySearch（a1659746547）；面板与数据路径均为 Libris，仅内部程序集与宿主 DLL 文件名保留 LibrarySearch 标识。

用户请下载仓库 Releases 中的完整安装包，并运行其中的 Install.cmd。此目录用于开发，不是安装包。

反馈：https://github.com/LLCHARLES/libris/issues

构建与接口验证见根目录 BUILDING.md。宿主 DLL 是冻结的 SDK 适配基线（v0.1 仅改写其中用户可见名称字符串为 Libris），常规功能变更通过重建共享核心完成。
