@echo off
rem Launcher for Zen Garden Backup. Builds on first run if needed.
set PROJECT=%~dp0src\ZenGardenBackup\ZenGardenBackup.csproj
set EXE=%~dp0src\ZenGardenBackup\bin\Release\net10.0-windows\ZenGardenBackup.exe

if not exist "%EXE%" (
    echo Building...
    dotnet build "%PROJECT%" -c Release -v minimal || goto :failed
)

start "" "%EXE%"
exit /b 0

:failed
echo.
echo Build failed. Make sure the .NET 10 SDK is installed.
pause
exit /b 1
