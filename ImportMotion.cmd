@echo off
cd /d "%~dp0"
".mocap\Scripts\python.exe" "MotionCapture\import_video.py"
if errorlevel 1 pause
