@echo off
title StokPusula - telefon baglantisi acik
cd /d "%~dp0StokPusula"
set STOKPUSULA_TARAYICI=1
echo StokPusula ayni Wi-Fi agindaki telefonlara aciliyor.
echo Guvenlik duvari sorarsa OZEL AGLAR kutusunu isaretleyip izin verin.
echo Yalnizca kendi ev veya dukkan aginizda kullanin, ortak Wi-Fi'da kullanmayin.
echo Program acikken bu pencereyi kapatmayin.
dotnet run --launch-profile http -- --urls http://0.0.0.0:5175
pause
