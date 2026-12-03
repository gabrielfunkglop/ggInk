@echo off
rem Builds and installs ggInk for the current user. Arguments are passed on, e.g. install.cmd -Launch -Desktop
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
if errorlevel 1 pause
