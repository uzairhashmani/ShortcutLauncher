@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF

if not exist "%CSC%" (
    echo ERROR: C# compiler not found at %CSC%
    exit /b 1
)

echo Compiling ShortcutLauncher.exe...
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ ^
  /win32icon:"%~dp0assets\ShortcutLauncher.ico" ^
  /resource:"%~dp0assets\ShortcutLauncher.png",ShortcutLauncher.app_icon.png ^
  /out:"%~dp0ShortcutLauncher.exe" ^
  /reference:System.dll ^
  /reference:System.Core.dll ^
  /reference:System.Drawing.dll ^
  /reference:System.Windows.Forms.dll ^
  /reference:System.Web.Extensions.dll ^
  /reference:System.Xaml.dll ^
  /reference:"%WPF%\WindowsBase.dll" ^
  /reference:"%WPF%\PresentationCore.dll" ^
  /reference:"%WPF%\PresentationFramework.dll" ^
  "%~dp0src\Models.cs" ^
  "%~dp0src\ConfigStore.cs" ^
  "%~dp0src\ChromeLauncher.cs" ^
  "%~dp0src\IconService.cs" ^
  "%~dp0src\HotkeyManager.cs" ^
  "%~dp0src\AppIcon.cs" ^
  "%~dp0src\UiHelpers.cs" ^
  "%~dp0src\CardEditorDialog.cs" ^
  "%~dp0src\SettingsDialog.cs" ^
  "%~dp0src\MainWindow.cs" ^
  "%~dp0src\Program.cs"

if errorlevel 1 (
    echo ShortcutLauncher.exe build FAILED.
    exit /b 1
)

echo Build SUCCEEDED: %~dp0ShortcutLauncher.exe

echo Compiling ShortcutLauncherSetup.exe...
"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ ^
  /win32icon:"%~dp0assets\ShortcutLauncher.ico" ^
  /resource:"%~dp0assets\ShortcutLauncher.png",ShortcutLauncher.app_icon.png ^
  /resource:"%~dp0ShortcutLauncher.exe",ShortcutLauncher.payload_exe ^
  /resource:"%~dp0README.md",ShortcutLauncher.payload_readme ^
  /out:"%~dp0ShortcutLauncherSetup.exe" ^
  /reference:System.dll ^
  /reference:System.Core.dll ^
  /reference:System.Drawing.dll ^
  /reference:System.Windows.Forms.dll ^
  /reference:System.Xaml.dll ^
  /reference:"%WPF%\WindowsBase.dll" ^
  /reference:"%WPF%\PresentationCore.dll" ^
  /reference:"%WPF%\PresentationFramework.dll" ^
  "%~dp0installer\InstallerProgram.cs"

if errorlevel 1 (
    echo ShortcutLauncherSetup.exe build FAILED.
    exit /b 1
)

echo Build SUCCEEDED: %~dp0ShortcutLauncherSetup.exe
endlocal
