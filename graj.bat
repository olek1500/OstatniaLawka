@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo Brak dotnet. Zainstaluj .NET SDK 10. & pause & exit /b 1)
set "GODOT="
for /f "delims=" %%G in ('where godot_console 2^>nul') do if not defined GODOT set "GODOT=%%G"
if not defined GODOT for /f "delims=" %%G in ('dir /b /s "%LOCALAPPDATA%\Microsoft\WinGet\Packages\Godot_v*_mono_win64_console.exe" 2^>nul') do if not defined GODOT set "GODOT=%%G"
if not defined GODOT (echo Nie znalazlem Godota. & pause & exit /b 1)
echo Kompiluje...
dotnet build OstatniaLawka.csproj -nologo -v q > kompilacja.log 2>&1
if errorlevel 1 (
  type kompilacja.log
  echo.
  echo KOMPILACJA NIE PRZESZLA. Szczegoly: kompilacja.log
  pause
  exit /b 1
)
rem Import tylko za pierwszym razem i po zmianie nagran (nazwa, rozmiar, data).
set "LISTA=%TEMP%\ostatnialawka_nagrania.txt"
(for %%F in (Audio\Nagrania\*.wav Audio\Nagrania\*.ogg) do @echo %%~nxF %%~zF %%~tF) > "%LISTA%"
set "IMPORT="
if not exist ".godot\imported" set "IMPORT=1"
fc "%LISTA%" ".godot\nagrania.txt" >nul 2>nul || set "IMPORT=1"
if defined IMPORT (
  echo Wczytuje nagrania...
  "%GODOT%" --headless --path . --import > import.log 2>&1
  if exist ".godot\imported" copy /y "%LISTA%" ".godot\nagrania.txt" >nul
)
echo Gra dziala. Log: gra.log
"%GODOT%" --path . %GRA_ARGS% > gra.log 2>&1
