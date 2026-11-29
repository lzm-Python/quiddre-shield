@echo off
rem Quiddre Shield 1.5 - C# .NET Framework 4.8 编译脚本
rem 只需系统自带的 csc.exe，零第三方依赖，产物约 210KB
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe
cd /d "%~dp0"
"%CSC%" /nologo /target:winexe /optimize+ /platform:anycpu ^
 /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Security.dll ^
 /win32icon:"%~dp0..\assets\icon.ico" ^
 "/out:Quiddre Shield.exe" ^
 Core.cs Deep.cs Env.cs Hung.cs Map.cs Pages.cs Pages2.cs Main.cs SelfTest.cs Tools.cs
echo done: Quiddre Shield.exe
pause
