# VRC Hot Upload Tool V1.4.1 — Open Source Local Edition

这是 VRChat 热上传工具 **V1.4.1** 的开源本地版源码。

## 重要范围说明

本开源版为了确保不包含任何连接到原作者后端/私有基础设施的能力，做了安全裁剪：

- **仅保留本地缓存工作台**：扫描 VRChat 本地缓存、列表/过滤、导出 `.vrca` / `.vrcw`、本地 AssetRipper 调用等。
- **已移除云端后端/EOS 自动启动/远程中继/租约系统**：
  - 删除原 `QueueBackend.cs` 云端队列客户端；
  - 删除远程 `LocalRelay.cs` 端口转发实现；
  - 用 `LocalOnlyBackend.cs` / `LocalOnlyRelay.cs` 占位，任何云端调用会立即抛错，且不会打开任何网络连接；
  - “启用后端”按钮已被禁用并标记为“云端后端已移除”。
- **不包含**任何后端地址、端口、管理密钥、服务器 IP、内网地址、私钥或个人路径。
- **不包含**内嵌二进制 payload、原生 DLL、EOSSDK、Injector、EXE、构建产物或压缩包；仅包含可审计的 C# 源码。
- 原版中依赖闭源注入模块/远程后端的自动启动能力不在本仓库范围内。

## 目录结构

```text
client/    热上传工具 V1.4.1 客户端源码（本地缓存工作台版）
  MainForm.cs             WinForms 主界面与缓存/AssetRipper 逻辑
  UiTheme.cs              界面主题
  Program.cs              入口
  LocalOnlyBackend.cs     云端后端的纯本地占位（无网络）
  LocalOnlyRelay.cs       远程中继的纯本地占位（无网络）
  VrcModelRipper.csproj   .NET 6 WinForms 项目
updater/   自动更新器源码（VrcAutoLoader，V1.4.1 适配版）
  MainForm.cs / Program.cs / VrcAutoLoader.csproj
LICENSE
```

`updater/` 仅提供更新器源码骨架；原版内嵌的 `payload.zip`（二进制负载）不在开源范围内，因此直接构建出的 updater 不包含运行负载。

## 构建

需要 .NET 6 SDK（Windows）：

```powershell
# 本地缓存工作台客户端
dotnet build .\client\VrcModelRipper.csproj -c Release

# 更新器源码（不含内嵌 payload）
dotnet build .\updater\VrcAutoLoader.csproj -c Release -r win-x64 --self-contained true
```

客户端在 Windows 上运行，依赖本地已安装的 VRChat 缓存目录与（可选的）本地 AssetRipper。

## 开源版功能

- 扫描 VRChat 缓存目录中的 `__data` / TXT sidecar
- 识别 Avatar → `.vrca`、World → `.vrcw`
- 列表、筛选、排序、批量导出
- 调用本地 AssetRipper 导出资源
- 严格本地运行：不连接任何远程队列、后端或中继服务

## 安全审计

仓库生成前已对全部文本文件做正则扫描，确认不包含 IPv4/IPv6 地址、后端域名/端口、管理密钥、个人路径或原始 payload/二进制。
详见 `SECURITY_AUDIT.md`。
