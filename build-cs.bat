@echo off
rem Quiddre Shield 2.0 - C# .NET Framework 4.8 编译脚本
rem 只需系统自带的 csc.exe，零第三方依赖，产物约 272KB
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe
cd /d "%~dp0"
if not exist "Core.cs" if exist "cs\Core.cs" cd /d "%~dp0cs"
set ICO=%~dp0assets\icon.ico
if not exist "%ICO%" set ICO=%~dp0..\assets\icon.ico
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu ^
 /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Security.dll ^
 /win32icon:"%ICO%" ^
 "/out:Quiddre Shield.exe" ^
 Theme.cs Core.cs Deep.cs Env.cs Hung.cs Map.cs MemInfo.cs Pages.cs Pages2.cs Pages3.cs Main.cs SelfTest.cs Tools.cs Rm.cs Svc.cs Guard.cs Checks.cs Tray.cs
echo done: Quiddre Shield.exe
pause
