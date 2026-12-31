# Installer

目标：WiX 5 Bundle（Setup.exe）内含 x64 / ARM64 自包含 MSI。

当前仓库先用 `scripts/publish.ps1` 产出：

- `artifacts/service/win-x64|win-arm64`
- `artifacts/desktop/win-x64|win-arm64`

下一步将 `Package.wxs` / `Bundle.wxs` 指向上述目录，安装到：

- 程序：`Program Files\ShutdownAssistant`
- 数据：`ProgramData\ShutdownAssistant`

安装时注册 Windows Service `ShutdownAssistant`，并创建开始菜单快捷方式。
