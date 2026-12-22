@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo http://localhost:5187
echo Logins: %CD%\Sql.local
dotnet run --project "Задание 4\Bulki\backend\BulkiApi"
pause
