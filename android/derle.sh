#!/bin/bash
# Gerekenler (Ubuntu): default-jdk-headless aapt apksigner zipalign dalvik-exchange android-sdk-platform-23
set -euo pipefail
cd "$(dirname "$0")"
J=/usr/lib/android-sdk/platforms/android-23/android.jar
ANAHTAR=${ANAHTAR:-../android.keystore}
rm -rf build; mkdir -p build/s
javac -nowarn --release 8 -encoding UTF-8 -classpath $J -d build/s src/com/stokpusula/telefon/*.java
dalvik-exchange --dex --min-sdk-version=26 --output=build/classes.dex build/s
aapt package -f -M AndroidManifest.xml -S res -I $J -0 arsc -F build/ham.apk
(cd build && aapt add ham.apk classes.dex >/dev/null)
zipalign -f -p 4 build/ham.apk build/hiza.apk
apksigner sign --ks "$ANAHTAR" --ks-pass "pass:${SIFRE:-stokpusula}" --min-sdk-version 26 --out ../StokPusula_Telefon.apk build/hiza.apk
