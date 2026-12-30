#!/bin/sh
# Builds the self-checking APK of each Android level: out/prova21.apk ... usage: provas/build.sh [levels]
set -e
cd "$(dirname "$0")"; SDK=~/Library/Android/sdk; BT=$SDK/build-tools/36.0.0; JAR=$SDK/platforms/android-36/android.jar
export JAVA_HOME=/opt/homebrew/opt/openjdk@17; PATH=$JAVA_HOME/bin:$PATH; mkdir -p out
KEY=~/.android/debug.keystore
one() {
  L=$1; W=$(mktemp -d)
  sed "s/@L@/$L/g" AndroidManifest.xml > $W/AndroidManifest.xml
  $BT/aapt2 link -I $JAR --manifest $W/AndroidManifest.xml -o $W/p.apk
  javac --release 11 -Xlint:-options -nowarn -cp $JAR -d $W/c $(find comum $L -name '*.java')
  java -cp $BT/lib/d8.jar com.android.tools.r8.D8 --release --min-api $L --lib $JAR --output $W $(find $W/c -name '*.class')
  (cd $W && zip -q p.apk classes.dex)
  $BT/zipalign -f 4 $W/p.apk $W/a.apk
  $BT/apksigner sign --ks $KEY --ks-pass pass:android --out out/prova$L.apk $W/a.apk
  printf 'prova%s dex %s\n' $L "$(head -c 7 $W/classes.dex | tail -c 3)"; rm -r "$W" out/*.idsig 2>/dev/null || true
}
for l in ${@:-21 24 26 29}; do one $l & done; wait
