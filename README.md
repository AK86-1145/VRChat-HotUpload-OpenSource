# VRChat 热上传工具 · GitHub 开源版

**作者：哈基米涵涵涵涵**

本仓库是「VRChat 热上传工具」的公开学习版源码，由作者哈基米涵涵涵涵从整合工具中抽取**本地缓存处理功能**并重新整理发布。  
开源版只保留缓存扫描、`.vrca` 导出、AssetRipper 本地解包和缓存清理；**不包含任何可连接作者服务器、远程启动游戏、注入 DLL、替换 EOS 运行库或加入线上队列的功能**。

> 开源版可以完全离线运行。它不会向作者或任何第三方服务器发送请求、遥测、密钥或用户数据。

## 开源版包含什么

- 扫描 VRChat `Cache-WindowsPlayer` 目录中的 `__data` 文件。
- 识别 UnityFS 资源包并显示大小、Unity 版本、修改时间与缓存路径。
- 将选中的 `__data` 复制导出为 `.vrca`。
- 将选中缓存复制为同目录上级的 `123.vrca`。
- 调用**用户自己选择安装的** AssetRipper 无头服务，把 `.vrca` 导出为 Unity 工程。
- 删除选中缓存或清空全部缓存。
- 按列排序、按名称/版本筛选。

## 开源版故意不包含什么

以下内容属于作者线上服务/整合部署部分，**不在本仓库中**：

| 已移除内容 | 说明 |
|---|---|
| 线上热上传后端地址与端口 | 仓内没有生产服务器地址、管理地址或节点地址 |
| 队列申请、租约、心跳、释放客户端 | 不包含 `QueueBackend` 客户端，不会加入任何线上队列 |
| 远程 worker 启动/控制 | 不会通过 SSH、HTTP 或其它方式启动作者电脑上的任何进程 |
| DLL 注入与注入器 | 不包含注入器、注入 DLL、注入逻辑或自动注入代码 |
| EOSSDK / 运行库替换 | 不包含替换版 EOSSDK、`libwinpthread` 部署逻辑或相关二进制 |
| 本机回环中继 | 不包含 `LocalRelay` 或任何到线上节点的隧道 |
| 管理密钥 / Token / 私钥 | 不包含任何生产密钥、访问令牌、账号、Cookie 或 SSH 私钥 |
| QQ / 端口监控 / 恢复工具 | 属于另外的运维工具，不在本仓库 |

仓库文件中**没有对真实地址做打码、隐藏或混淆**：相关常量、代码、配置、二进制和日志均已删除。  
开源版源代码不引用、也不编译任何生产后端模块。

开源版唯一使用的网络通信是**用户本机 AssetRipper 的 localhost 接口**，用于用户主动发起的解包操作；不存在其它 HTTP/WebSocket/TCP 客户端，不包含遥测或自动更新。

## 界面

窗口标题：

```text
VRChat 热上传工具 · GitHub 开源版 — 作者：哈基米涵涵涵涵
```

打开后默认定位：

```text
缓存：%USERPROFILE%\AppData\LocalLow\VRChat\VRChat\Cache-WindowsPlayer
输出：%USERPROFILE%\Documents\VRChatRipped
```

右下角提示：

```text
GitHub 开源版仅含本地缓存扫描 / VRCA 导出 / AssetRipper 解包，不含热上传联网后端
```

## 环境要求

- Windows 10/11 x64
- .NET 6 SDK（从源码构建时需要）
- AssetRipper 2.0.0 Windows x64（可选；项目不内置，需用户自行安装并在界面里选择目录）

## 构建

在仓库根目录执行：

```powershell
dotnet build .\src\VrcHotUpload.OpenSource\VrcHotUpload.OpenSource.csproj -c Release
```

发布单文件自包含 EXE：

```powershell
dotnet publish .\src\VrcHotUpload.OpenSource\VrcHotUpload.OpenSource.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o .\dist
```

输出：

```text
dist\VrcHotUpload.OpenSource.exe
```

## 使用

1. 运行 `VrcHotUpload.OpenSource.exe`。
2. 确认缓存目录，点击「扫描缓存」。
3. 勾选需要的 UnityFS 条目：
   - 「复制 __data 为 123.vrca 到上级」：在缓存项上级目录生成 `123.vrca`。
   - 双击单条缓存或使用导出流程：将缓存复制到输出目录，文件名形如 `cache_<root>_<leaf>.vrca`。
   - 「用 AssetRipper 解包选中」：需要先点「AssetRipper 目录...」指向已安装的 AssetRipper 文件夹，程序会启动其本地无头服务并把选中的 `.vrca` 导出到 `输出目录\AssetRipperExport`。
4. 「一键删除选中缓存」/「一键清空全部缓存」会永久删除 VRChat 缓存目录，执行前会二次确认。

## 目录结构

```text
.
├─ README.md
├─ LICENSE
├─ .gitignore
├─ docs/
│  └─ PROTOCOL.md                 原线上后端的抽象设计说明（无地址、无可运行服务端）
└─ src/
   └─ VrcHotUpload.OpenSource/
      ├─ VrcHotUpload.OpenSource.csproj
      ├─ Program.cs                程序入口
      └─ MainForm.cs               离线 UI：缓存扫描 / VRCA 导出 / AssetRipper 解包
```

## 开源版与作者线上整合版的边界

作者线上整合版还包含 Linux 队列调度、worker 冷启动、租约与心跳、Windows 本机回环中继、进程注入、EOSSDK 替换和游戏启动等模块。这些模块依赖作者自己的服务器、私有运行库和私有二进制，**未随本仓库发布，也不在开源版编译产物中**。

如果你是从其它渠道获得所谓“开源版可执行文件”，请以本仓库源码重新构建的产物为准。本仓库不提供任何线上服务、账号、激活码、密钥或节点。

## 第三方组件

- AssetRipper 是独立的第三方开源项目，本仓库不分发其二进制或源码。请从其官方仓库获取并遵守其许可证。
- VRChat 是 VRChat Inc. 的商标/产品，本工具与 VRChat 官方无关。

## 许可证

[MIT License](LICENSE) © 2026 哈基米涵涵涵涵
