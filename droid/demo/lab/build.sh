#!/bin/sh
# lab.apk: the second test app. usage: build.sh
set -e
cd "$(dirname "$0")"; SDK=~/Library/Android/sdk; BT=$SDK/build-tools/36.0.0; JAR=$SDK/platforms/android-36/android.jar
W=$(mktemp -d); export JAVA_HOME=/opt/homebrew/opt/openjdk@17; PATH=$JAVA_HOME/bin:$PATH
$BT/aapt2 compile --dir res -o $W/res.zip
$BT/aapt2 link -I $JAR --manifest AndroidManifest.xml -A assets --java $W/gen -o $W/lab.apk $W/res.zip
javac --release 8 -Xlint:-options -nowarn -encoding UTF-8 -cp $JAR -d $W/classes $(find src $W/gen -name '*.java')
java -cp $BT/lib/d8.jar com.android.tools.r8.D8 --release --min-api 19 --lib $JAR --output $W $(find $W/classes -name '*.class')
(cd $W && zip -q lab.apk classes.dex)
cp $W/lab.apk lab.apk; rm -r "$W"; ls -la lab.apk
