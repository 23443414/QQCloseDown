# Windows 关机助手

本机定时关机 + 可选 QQ/巴法云遥控。需要 .NET 10 SDK。

- 设计：`docs/superpowers/specs/`
- 计划：`docs/superpowers/plans/`

## 开发运行

```powershell
dotnet test
dotnet run --project src/ShutdownAssistant.Service
dotnet run --project src/ShutdownAssistant.Desktop
```

## 安装

- 开发机：管理员运行 `scripts/install-local.ps1`
- MSI：`scripts/build-installer.ps1 win-x64`
