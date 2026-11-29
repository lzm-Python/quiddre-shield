@echo off
rem Quiddre Shield 瘦身打包（约 7.9 MB，不加排除项是 11.7 MB）
rem 若本机装了多个 Python，把 PY 改成带 psutil / PyInstaller 的那个绝对路径
cd /d "%~dp0"
set "PY=python"
"%PY%" -m PyInstaller --noconfirm --clean --onefile --windowed ^
  --name "Quiddre Shield" ^
  --icon "%~dp0assets\icon.ico" ^
  --additional-hooks-dir hooks ^
  --exclude-module _hashlib --exclude-module _ssl --exclude-module ssl ^
  --exclude-module unittest --exclude-module pydoc --exclude-module doctest ^
  --exclude-module lib2to3 --exclude-module distutils --exclude-module setuptools ^
  --exclude-module pip --exclude-module pkg_resources ^
  --exclude-module email --exclude-module http --exclude-module html --exclude-module xml ^
  --exclude-module sqlite3 --exclude-module _sqlite3 ^
  --exclude-module pyexpat --exclude-module _elementtree ^
  --exclude-module unicodedata --exclude-module decimal --exclude-module _decimal ^
  --exclude-module lzma --exclude-module _lzma --exclude-module bz2 --exclude-module _bz2 ^
  QuiddreShield.py
copy /y "dist\Quiddre Shield.exe" ".\Quiddre Shield.exe"
