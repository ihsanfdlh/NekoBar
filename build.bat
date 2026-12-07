@echo off
cd /d "%~dp0"
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF
set FX=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set WINMD=C:\Windows\System32\WinMetadata

"%CSC%" /nologo /target:winexe /optimize+ /win32icon:src\cat.ico /out:NekoBar.exe ^
  /r:"%WPF%\PresentationFramework.dll" ^
  /r:"%WPF%\PresentationCore.dll" ^
  /r:"%WPF%\WindowsBase.dll" ^
  /r:"%FX%\System.Xaml.dll" ^
  /r:"%FX%\System.Windows.Forms.dll" ^
  /r:"%FX%\System.Drawing.dll" ^
  /r:"%FX%\System.Web.Extensions.dll" ^
  /r:"%FX%\System.Runtime.dll" ^
  /r:"%FX%\System.Runtime.WindowsRuntime.dll" ^
  /r:"%WINMD%\Windows.Media.winmd" ^
  /r:"%WINMD%\Windows.Foundation.winmd" ^
  /r:"%WINMD%\Windows.Storage.winmd" ^
  /r:"%WINMD%\Windows.UI.winmd" ^
  /r:"%WINMD%\Windows.ApplicationModel.winmd" ^
  src\Program.cs src\Settings.cs src\Themes.cs src\UpdateService.cs src\NativeMethods.cs src\SpectrumAnalyzer.cs src\Icons.cs src\AudioService.cs src\MediaService.cs src\LyricsService.cs src\ScreenTimeService.cs src\NotificationService.cs src\ReminderService.cs src\DynamicIslandWindow.cs src\SettingsWindow.cs

if errorlevel 1 (
    echo Build FAILED!
    pause
    exit /b 1
)
echo Build SUCCESS: NekoBar.exe

"%CSC%" /nologo /target:winexe /optimize+ /win32icon:src\cat.ico /out:NekoBarSetup.exe ^
  /r:"%WPF%\PresentationFramework.dll" ^
  /r:"%WPF%\PresentationCore.dll" ^
  /r:"%WPF%\WindowsBase.dll" ^
  /r:"%FX%\System.Xaml.dll" ^
  /r:"%FX%\System.Windows.Forms.dll" ^
  /r:"%FX%\System.Drawing.dll" ^
  /resource:NekoBar.exe,NekoBar.exe ^
  installer\InstallerWindow.cs

if errorlevel 1 (
    echo Installer Build FAILED!
    pause
    exit /b 1
)
echo Build SUCCESS: NekoBarSetup.exe
