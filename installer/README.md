# Installer

## 开发机快速安装（推荐联调）

管理员 PowerShell：

```powershell
.\scripts\install-local.ps1
.\scripts\uninstall-local.ps1
```

会自包含发布到 `Program Files\ShutdownAssistant`，注册 Windows Service `ShutdownAssistant`，并创建开始菜单快捷方式。数据目录：`ProgramData\ShutdownAssistant`。

## WiX MSI

需要全局 WiX CLI（`dotnet tool install -g wix`）。

```powershell
.\scripts\build-installer.ps1 win-x64
# 或
.\scripts\build-installer.ps1 win-arm64
```

产物：`artifacts/installer/<rid>/ShutdownAssistant-<rid>.msi`

`Package.wxs` 安装文件与开始菜单、数据目录环境变量。

Windows Service 注册请用管理员脚本（与 MSI 配套）：

```powershell
.\scripts\install-local.ps1   # 发布并注册服务
```

未签名 MSI 可能触发 SmartScreen，属预期。
