#!/bin/bash
# Cần: aapt zipalign apksigner dalvik-exchange, JDK, android.jar (API 23 cho tài nguyên, API 34 để biên dịch)
set -e; : "${KS_PASS:?đặt mật khẩu cho khoá ký}"; export KS_PASS; cd "$(dirname "$0")"; O=${OUT:?}; J=${API34:?}; A=/usr/lib/android-sdk/platforms/android-23/android.jar
mkdir -p $O/gen $O/cls $O/assets; cp ../index.html $O/assets/
aapt package -f -m -J $O/gen -M AndroidManifest.xml -S res -A $O/assets -I $A -F $O/raw.apk
javac -nowarn --release 8 -encoding UTF-8 -classpath $J -d $O/cls $(find src $O/gen -name '*.java')
dalvik-exchange --dex --min-sdk-version=23 --output=$O/classes.dex $O/cls
(cd $O && aapt add raw.apk classes.dex >/dev/null); zipalign -f 4 $O/raw.apk $O/al.apk
[ -f $O/key.jks ] || keytool -genkeypair -keystore $O/key.jks -storepass:env KS_PASS -keypass:env KS_PASS -alias k -keyalg RSA -keysize 2048 -validity 10000 -dname CN=ClawdLake
apksigner sign --ks $O/key.jks --ks-pass env:KS_PASS --out ../Clawd_Wallpaper.apk $O/al.apk; rm -f ../Clawd_Wallpaper.apk.idsig
