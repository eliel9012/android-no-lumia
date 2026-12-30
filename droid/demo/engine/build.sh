#!/bin/sh
# engine.dex (interpreter) and expected.txt (JVM) from Engine.java. usage: build.sh
set -e
cd "$(dirname "$0")"; SDK=~/Library/Android/sdk; BT=$SDK/build-tools/36.0.0; JAR=$SDK/platforms/android-36/android.jar
W=$(mktemp -d); export JAVA_HOME=/opt/homebrew/opt/openjdk@17; PATH=$JAVA_HOME/bin:$PATH
javac --release 8 -Xlint:-options -nowarn -encoding UTF-8 -d $W Engine.java Oracle.java
java -Dfile.encoding=UTF-8 -Duser.language=en -Duser.country=US -cp $W Oracle expected.txt
rm $W/Oracle*.class
java -cp $BT/lib/d8.jar com.android.tools.r8.D8 --release --min-api 19 --lib $JAR --output $W $W/*.class
cp $W/classes.dex engine.dex; rm -r "$W"; ls -la engine.dex expected.txt
