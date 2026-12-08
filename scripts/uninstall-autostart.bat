@echo off
chcp 65001 >nul
setlocal

echo 正在停止 ZoteroPdf2zhGuard.exe ...
taskkill /IM ZoteroPdf2zhGuard.exe /F >nul 2>&1

echo 正在移除开机自启项...
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "ZoteroPdf2zhGuard" /f >nul 2>&1

echo [完成] 已卸载联动自启。
endlocal
pause
