#!/bin/bash
# Builds a new Windows release without Unity: the previous release's player with a freshly
# compiled Assembly-CSharp.dll and the changed resources put in by patch_resources.py.
#
# Usage: Tools/release.sh [alpha|beta] X.Y [Resource ...]
#   alpha|beta  the stage of the new version; left out, it stays that of the previous one
#   X.Y       the new version, e.g. 3.4 (the previous one and its stage are read from Downloads/Launcher.cs)
#   Resource  names in Assets/FoE/Resources that are new or changed: Mill (Mill.bytes), MillSkin
#             (MillSkin.png) ... Icons.bytes is always included.
# Before running, write the README section for the new version and point its download links at
# <stage>-X.Y with the sizes written as ZIPSIZE МіБ and EXESIZE МіБ: the script fills them in.
# Shaders cannot change this way: only those already in the player (Craft, Grove, Uniform,
# ValleyPaint, Meadow and the built-in ones) are available.
# Needs: mono-complete (mcs, mono, System.Windows.Forms), zip, unzip, python3 with UnityPy and pillow.
set -e
cd "$(dirname "$0")/.."
PSTAGE=$(grep -o 'AssemblyTitle("The Fall of Empires [a-z]*' Downloads/Launcher.cs|grep -o '[a-z]*$')
STAGE=$PSTAGE;if [[ $1 =~ ^(alpha|beta)$ ]];then STAGE=$1;shift;fi
NEW=$1;shift
[[ $NEW =~ ^[0-9]+\.[0-9]+$ ]] || { echo "usage: Tools/release.sh [alpha|beta] X.Y [Resource ...]";exit 1;}
PREV=$(grep -o 'AssemblyVersion("[0-9]*\.[0-9]*' Downloads/Launcher.cs|grep -o '[0-9]*\.[0-9]*$')
ROOT=$PWD;WORK=${WORK:-/tmp/foe-release};NAME=TheFallOfEmpires-$STAGE-$NEW
echo "$PSTAGE $PREV -> $STAGE $NEW"
# 1. Version numbers.
if [ "$PSTAGE $PREV" != "$STAGE $NEW" ]; then
  sed -i "s/The Fall of Empires $PSTAGE $PREV/The Fall of Empires $STAGE $NEW/g; s/AssemblyVersion(\"$PREV\.0\.0\")/AssemblyVersion(\"$NEW.0.0\")/; s/\"$PSTAGE-$PREV-\"+/\"$STAGE-$NEW-\"+/" Downloads/Launcher.cs
  sed -i "s/bundleVersion=\"$PREV\.0-$PSTAGE\"/bundleVersion=\"$NEW.0-$STAGE\"/" Assets/Editor/EmpiresBuild.cs
  sed -i "s/\"$PSTAGE $PREV   ·   /\"$STAGE $NEW   ·   /" Assets/FoE/Runtime/Hud.cs
fi
grep -q "$STAGE $NEW   ·   " Assets/FoE/Runtime/Hud.cs
# 2. The previous player (BASE_STAGE and BASE_VERSION name another release in Downloads).
BASE=$PREV;BSTAGE=$PSTAGE
[ -f Downloads/TheFallOfEmpires-$BSTAGE-$BASE-Windows.zip ]||{ BASE=${BASE_VERSION:?set BASE_VERSION to a release in Downloads};BSTAGE=${BASE_STAGE:-$PSTAGE};}
rm -rf "$WORK";mkdir -p "$WORK/prev"
unzip -q Downloads/TheFallOfEmpires-$BSTAGE-$BASE-Windows.zip -d "$WORK/prev"
mv "$WORK/prev/TheFallOfEmpires-$BSTAGE-$BASE" "$WORK/player"
M="$WORK/player/TheFallOfEmpires_Data/Managed"
# 3. Scripts.
refs=$(ls "$M"/UnityEngine*.dll "$M"/Unity.*.dll|sed 's/^/-r:/'|tr '\n' ' ')
mcs -target:library -optimize+ -nowarn:0169,0414,0649,0219,0162,0618 -out:"$WORK/Assembly-CSharp.dll" -r:"$M/netstandard.dll" $refs $(find Assets/FoE/Runtime -name '*.cs') 2>&1|grep -v "warning CS"||true
[ -f "$WORK/Assembly-CSharp.dll" ]
cp "$WORK/Assembly-CSharp.dll" "$M/Assembly-CSharp.dll"
# 4. Resources.
python3 Tools/patch_resources.py "$WORK/player" "$@"
# 5. ZIP and the one-file EXE (the launcher carries the zipped player as a resource).
build(){
  cp README.md "$WORK/player/README.md"
  rm -f "$WORK/game.zip";(cd "$WORK/player"&&zip -qr -X ../game.zip .)
  mcs -target:winexe -optimize+ -r:System.Windows.Forms -r:System.IO.Compression -r:System.IO.Compression.FileSystem -resource:"$WORK/game.zip",game.zip -out:Downloads/$NAME-Windows.exe Downloads/Launcher.cs 2>&1|grep -v "warning CS"||true
  rm -rf "$WORK/zt";mkdir -p "$WORK/zt";cp -a "$WORK/player" "$WORK/zt/$NAME"
  rm -f Downloads/$NAME-Windows.zip;(cd "$WORK/zt"&&zip -qr -X "$ROOT/Downloads/$NAME-Windows.zip" $NAME)
}
build
mib(){ python3 -c "import os,sys;print(round(os.path.getsize(sys.argv[1])/1048576))" "$1";}
Z=$(mib Downloads/$NAME-Windows.zip);X=$(mib Downloads/$NAME-Windows.exe)
sed -i "s/ZIPSIZE МіБ/$Z МіБ/; s/EXESIZE МіБ/$X МіБ/" README.md
build
# 6. Checks: the EXE unpacks and the ZIP holds exactly the player, with this DLL.
rm -rf "$WORK/ex" "$WORK/uz"
mono Downloads/$NAME-Windows.exe --extract "$WORK/ex" >/dev/null 2>&1||true
diff -rq "$WORK/ex" "$WORK/player";echo EXE-OK
mkdir "$WORK/uz";(cd "$WORK/uz"&&unzip -q "$ROOT/Downloads/$NAME-Windows.zip")
diff -rq "$WORK/uz/$NAME" "$WORK/player";echo ZIP-OK
cmp "$WORK/ex/TheFallOfEmpires_Data/Managed/Assembly-CSharp.dll" "$WORK/Assembly-CSharp.dll";echo DLL-OK
if grep -q "SIZE МіБ" README.md;then echo "README still has ZIPSIZE/EXESIZE";exit 1;fi
echo "ZIP $Z МіБ, EXE $X МіБ: Downloads/$NAME-Windows.zip, .exe"
