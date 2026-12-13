@echo off
rem GitPusher launcher - double-click to open the push tool
start "" powershell -NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File "%~dp0Tools\GitPusher\GitPusher.ps1"
