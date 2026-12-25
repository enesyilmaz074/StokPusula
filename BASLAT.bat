@echo off
title StokPusula
cd /d "%~dp0StokPusula"
set STOKPUSULA_TARAYICI=1
echo StokPusula aciliyor. Ilk acilis internet ister ve birkac dakika surebilir.
echo Program acikken bu pencereyi kapatmayin.
dotnet run --launch-profile http
pause
