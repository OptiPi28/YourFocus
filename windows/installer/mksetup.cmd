@echo off
cd /d C:\Users\mato\FokusZeit-Win
"%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" /Q YourFocus.iss
if errorlevel 1 (echo ISCC_FEHLER & exit /b 1)
dir C:\Users\mato\fkz_out\YourFocus_Setup_1.0.exe | findstr YourFocus
