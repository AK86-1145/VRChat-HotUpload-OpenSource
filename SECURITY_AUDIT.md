# Security Audit — V1.4.1 Open Source Local Edition

## 范围
本仓库仅包含本地缓存工作台客户端与更新器源码，不包含任何后端部署代码、原生二进制、payload 或闭源组件。

## 移除内容
- 云端队列客户端 QueueBackend.cs：完全移除，替换为无网络 LocalOnlyBackend.cs
- 远程端口中继 LocalRelay.cs：完全移除，替换为无网络 LocalOnlyRelay.cs
- 硬编码后端 IP、队列端口、管理密钥：全部移除
- VrcAutoLoader 内嵌的二进制 payload、VrcModelRipper 原版可执行文件、EOSSDK、Injector、原生 DLL：均未纳入仓库
- 个人路径、备份路径与私有工具路径：全部替换为通用占位

## 自动扫描结果
对仓库全部文本文件执行以下正则扫描，结果为 0 命中：
- IPv4 地址：\b(?:\d{1,3}\.){3}\d{1,3}\b
- 原后端 IP 前缀、内网 IP 前缀、队列端口
- 管理密钥标识 管理密钥标识
- 原注入模块名与私有工作路径
- URL / 域名 / 主机名（除 README 说明中的示例 example 外）

## 构建验证
使用 .NET 6 SDK 对 client/VrcModelRipper.csproj 执行 Release 构建：0 error，仅 3 个可空性警告。
