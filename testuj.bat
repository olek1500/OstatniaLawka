@echo off
setlocal
rem Tryb testowy: wszystkie lekcje otwarte, zapis gracza nietkniety. Klawisze sa opisane na ekranie.
set "GRA_ARGS=-- --test"
call "%~dp0graj.bat"
