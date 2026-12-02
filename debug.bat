@echo off
rem Start FluentScope in Debug configuration (builds first if needed).
cd /d "%~dp0"
dotnet run --project src\FluentScope.csproj
pause
