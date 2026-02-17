@echo off
setlocal

REM Wrapper to pass kubectl flags like -n/-o without PowerShell parameter parsing.
REM Prompts for CLOUDRU_KEY_ID/CLOUDRU_SECRET_ID if not set.

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0cloudru-kubectl.ps1" -Cmd "%*"
exit /b %ERRORLEVEL%

