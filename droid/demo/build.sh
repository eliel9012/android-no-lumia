#!/bin/sh
# Builds demo.apk with the Android SDK on the Mac. usage: build.sh [out.apk]
set -e
cd "$(dirname "$0")"; SDK=~/Library/Android/sdk; BT=$SDK/build-tools/36.0.0; JAR=$SDK/platforms/android-36/android.jar
OUT=${1:-demo.apk}; W=$(mktemp -d); export JAVA_HOME=/opt/homebrew/opt/openjdk@17; PATH=$JAVA_HOME/bin:$PATH
$BT/aapt2 compile --dir res -o $W/res.zip
$BT/aapt2 link -I $JAR --manifest AndroidManifest.xml --java $W/gen -o $W/demo.apk $W/res.zip
javac --release 8 -Xlint:-options -nowarn -cp $JAR -d $W/classes $(find src $W/gen -name '*.java')
java -cp $BT/lib/d8.jar com.android.tools.r8.D8 --release --min-api 19 --lib $JAR --output $W $(find $W/classes -name '*.class')
(cd $W && zip -q demo.apk classes.dex)
cp $W/demo.apk "$OUT"; rm -r "$W"; ls -la "$OUT"
