@echo off
rem Builds GitUserSwitcher.exe with the C# compiler that ships with Windows (.NET Framework 4.x) - nothing to install.
setlocal
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\csc.exe" set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
if not exist "%FW%\csc.exe" (
  echo C# compiler not found: .NET Framework 4.x is required.
  exit /b 1
)
set CSC="%FW%\csc.exe" /nologo /codepage:65001 /optimize+
cd /d "%~dp0"
if not exist build mkdir build

rem 1) Generate the icon
%CSC% /target:exe /out:build\IconGen.exe /r:System.Drawing.dll tools\IconGen.cs || goto :fail
build\IconGen.exe assets\app.ico assets\app.png || goto :fail

rem 2) Build the app (WPF; XAML and icon are embedded as resources)
%CSC% /target:winexe /out:GitUserSwitcher.exe /win32icon:assets\app.ico ^
  /lib:"%FW%\WPF" ^
  /r:System.dll /r:System.Core.dll /r:System.Xaml.dll /r:System.Runtime.Serialization.dll ^
  /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll ^
  /resource:src\MainWindow.xaml,GitUserSwitcher.MainWindow.xaml ^
  /resource:assets\app.ico,GitUserSwitcher.app.ico ^
  src\GitUserSwitcher.cs src\Strings.cs || goto :fail

echo Done: %~dp0GitUserSwitcher.exe
exit /b 0

:fail
echo Build failed.
exit /b 1
