@echo off
chcp 65001 >nul
title PCZone Pro - Smart PC Builder
color 0b

echo =======================================================================
echo    PCZONE PRO - HE THONG BAN LINH KIEN PC ^& BUILD CAU HINH TU DONG
echo =======================================================================
echo.

cd /d "%~dp0"

:: Tat tien trinh cu neu dang chay de tranh xung dot port 5185
taskkill /F /IM PCZoneMVC.exe 2>nul

echo [*] Dang khoi dong Web Server tai: http://localhost:5185 ...
echo [*] Trinh duyet se tu dong mo sau 3 giay. Nhan Ctrl + C de dung may chu.
echo.

:: Mo trinh duyet sau 3 giay khi may chu da san sang
start "" cmd /c "timeout /t 3 /nobreak >nul & start http://localhost:5185"

dotnet run --launch-profile "http"

if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [LOI] Khong the khoi dong Web Server. Ma loi: %ERRORLEVEL%
)

pause
