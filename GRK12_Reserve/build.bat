@echo off
setlocal
cd /d "%~dp0"
dotnet build ".\src\GRK12\GRK12.csproj" -c Release
if errorlevel 1 (
  echo.
  echo Build failed. Read the error above and check Directory.Build.user.props.
  pause
  exit /b 1
)
echo.
echo Build succeeded. The mod should be deployed into LocalUserPresets.
pause
