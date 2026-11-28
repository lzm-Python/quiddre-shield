@echo off
cd /d "%~dp0"
py -3 -m PyInstaller --noconfirm --onefile --windowed --icon "%~dp0assets\icon.ico" --name "Quiddre Shield" --workpath build --specpath build --distpath . QuiddreShield.py
pause
