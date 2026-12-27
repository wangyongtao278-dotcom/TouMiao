@echo off
setlocal
cd /d "%~dp0"
set "fw=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "meta=%SystemRoot%\System32\WinMetadata"
if not exist build mkdir build
set "TEMP=%CD%\build"
set "TMP=%TEMP%"
set "opts=/nologo /utf8output /optimize+ /platform:x64 /r:"%fw%\System.Runtime.dll" /r:"%fw%\System.Runtime.WindowsRuntime.dll" /resource:assets\actions.png,actions.png"
set "refs=/r:"%meta%\Windows.Media.winmd" /r:"%meta%\Windows.Foundation.winmd""
"%fw%\csc.exe" %opts% %refs% /target:winexe /out:build\TouMiao.exe src\TouMiao.cs
if errorlevel 1 exit /b 1
copy /y TouMiao.ini build\TouMiao.ini >nul
if errorlevel 1 exit /b 1
echo Built build\TouMiao.exe
if /i not "%~1"=="test" exit /b 0
"%fw%\csc.exe" %opts% %refs% /define:TESTS /target:exe /out:build\Checks.exe src\TouMiao.cs tests\Checks.cs
if errorlevel 1 exit /b 1
build\Checks.exe
exit /b %errorlevel%


