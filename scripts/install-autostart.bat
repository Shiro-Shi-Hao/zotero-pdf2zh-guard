@echo off
chcp 65001 >nul
setlocal

set "ROOT_DIR=%~dp0.."
for %%I in ("%ROOT_DIR%") do set "ROOT_DIR=%%~fI"
set "EXE_PATH=%ROOT_DIR%\ZoteroPdf2zhGuard.exe"

if not exist "%EXE_PATH%" (
    echo [错误] 未找到 "%EXE_PATH%"，请先运行 scripts\build.bat 编译程序。
    pause
    exit /b 1
)

if not exist "%ROOT_DIR%\config.ini" (
    if exist "%ROOT_DIR%\config.example.ini" (
        copy "%ROOT_DIR%\config.example.ini" "%ROOT_DIR%\config.ini" >nul
        echo [提示] 已创建 config.ini，请确认其中 server_dir 与 Python 环境配置正确。
    )
)

echo 正在写入当前用户开机自启项...
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "ZoteroPdf2zhGuard" /t REG_SZ /d "\"%EXE_PATH%\"" /f >nul
if errorlevel 1 (
    echo [错误] 写入注册表失败。
    pause
    exit /b 1
)

echo 正在后台启动 ZoteroPdf2zhGuard.exe ...
start "" "%EXE_PATH%"

echo [完成] 已启用随 Zotero 自动联动启停！
endlocal
pause
