@echo off
cd /d "%~dp0"
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /out:GeoDownload.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.dll /reference:System.IO.Compression.FileSystem.dll GeoDownload.cs
if exist GeoDownload.exe (
  echo.
  echo GeoDownload.exe toiri hoyeche. Ekhon chalu hocche...
  start "" GeoDownload.exe
) else (
  echo.
  echo Exe banano jayni. Screenshot pathao.
  pause
)
