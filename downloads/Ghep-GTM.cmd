@echo off
setlocal
cd /d "%~dp0"
if not exist "GTM-win-x64.zip.001" goto missing
if not exist "GTM-win-x64.zip.002" goto missing
copy /y /b "GTM-win-x64.zip.001"+"GTM-win-x64.zip.002" "GTM-win-x64.zip" >nul
if errorlevel 1 goto failed
powershell -NoProfile -Command "if ((Get-FileHash -Algorithm SHA256 'GTM-win-x64.zip').Hash -ne '2C0B6DA5914718A8E93EA8A8BF8A2CED06E7EAC291602E2D424584B283237E2E') { exit 1 }"
if errorlevel 1 goto failed
echo Da ghep va kiem tra xong GTM-win-x64.zip.
echo Giai nen ZIP vao thu muc co quyen ghi, sau do mo GTM\GTM.exe.
pause
exit /b 0
:missing
echo Dat ca hai file .001 va .002 cung thu muc voi Ghep-GTM.cmd.
pause
exit /b 1
:failed
echo Ghep file khong thanh cong hoac ma kiem tra khong khop. Hay tai lai hai part.
pause
exit /b 1
