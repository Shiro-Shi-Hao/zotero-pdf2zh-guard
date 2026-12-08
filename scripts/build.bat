@echo off
chcp 65001 >nul
setlocal

set "ROOT_DIR=%~dp0.."
set "SRC_FILE=%ROOT_DIR%\src\ZoteroPdf2zhGuard.cs"
set "OUT_FILE=%ROOT_DIR%\ZoteroPdf2zhGuard.exe"

set "CSC_EXE=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC_EXE%" set "CSC_EXE=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "%CSC_EXE%" (
    echo [错误] 未找到 .NET Framework 4.x 编译器 csc.exe。
    pause
    exit /b 1
)

echo 正在编译 ZoteroPdf2zhGuard.exe ...
"%CSC_EXE%" /nologo /target:winexe /optimize+ /utf8output /out:"%OUT_FILE%" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.dll "%SRC_FILE%"
if errorlevel 1 (
    echo [错误] 编译失败。
    pause
    exit /b 1
)

echo [完成] 已生成: "%OUT_FILE%"
if not exist "%ROOT_DIR%\config.ini" (
    copy "%ROOT_DIR%\config.example.ini" "%ROOT_DIR%\config.ini" >nul
    echo [提示] 已自动生成初始 config.ini，请按本机路径修改后再运行 install-autostart.bat。
)
endlocal
pause
