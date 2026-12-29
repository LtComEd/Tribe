#!/bin/bash
# Draw the Unity art code outside Unity: compiles the real World/*.cs art
# files against UnityFake.cs (working stand-ins for the few Unity types they
# use) and renders PNGs.
#   preview.sh scene <view tiles> <out.png> <seed> <centre x> <centre y>
#   preview.sh fields <out.png>
#   preview.sh program <Main class> <program.cs> [args...]   # any preview program, e.g. EntrancePic
# New art files: list them in EXTRA_ART (space-separated paths), e.g.
#   EXTRA_ART="$REPO/Assets/Scripts/World/EntranceArt.cs" preview.sh program EntrancePic tools/EntrancePic.cs out.ppm
# A program writes a PPM (P6) and converts nothing; convert with the python line below.
# Example: preview.sh scene 40 /tmp/pv/s.png 7 200 200
# Needs python3 with opencv (pip install opencv-python-headless) for PPM → PNG.
REPO=${REPO:-/home/claude/tribe}
TOOLS=$(cd "$(dirname "$0")" && pwd)
OUT=${OUT:-/tmp/pv}
W=$REPO/Assets/Scripts/World
mkdir -p "$OUT"
ART="$EXTRA_ART $W/GroundTiles.cs $W/TransitionTiles.cs $W/GroundComposer.cs $W/ObjectArt.cs $W/ObjectSprites.cs $W/ResourceMarkers.cs $W/BuildingArt.cs $W/RoadTiles.cs $W/FieldTiles.cs $REPO/Assets/Scripts/Characters/SettlerArt.cs"
REFS="-r:System.Runtime.Serialization -r:System.Xml -r:System.Core -r:/usr/lib/cli/nunit.framework-2.6.3/nunit.framework.dll"
CORE="$(find $REPO/Assets/Scripts/Core -name '*.cs') $REPO/Tests/TribeGame.Core.Tests/Infrastructure/TestConfig.cs $REPO/Tests/TribeGame.Core.Tests/Infrastructure/TestJsonSerializer.cs"
FAKES="$TOOLS/UnityFake.cs $TOOLS/GameRootFake.cs"
rm -rf "$OUT/Config"; cp -r "$REPO/Assets/Resources/Config" "$OUT/"
case "$1" in
  scene)
    mcs -langversion:7.2 -nowarn:0219,0414,0649,0169,0162 -out:"$OUT/scene2.exe" -main:Scene2 $REFS $CORE $ART $FAKES "$TOOLS/Scene2.cs" 2>&1 | grep error | head
    (cd "$OUT" && mono scene2.exe "$2" "$OUT/frame.ppm" "$4" "$5" "$6") && python3 -c "import cv2,sys; cv2.imwrite(sys.argv[2], cv2.imread(sys.argv[1]))" "$OUT/frame.ppm" "$3" ;;
  fields)
    mcs -langversion:7.2 -nowarn:0219,0414,0649,0169,0162 -out:"$OUT/fieldpic.exe" -main:FieldPic $REFS $CORE $ART $FAKES "$TOOLS/FieldPic.cs" 2>&1 | grep error | head
    (cd "$OUT" && mono fieldpic.exe "$OUT/fields.ppm") && python3 -c "import cv2,sys; cv2.imwrite(sys.argv[2], cv2.imread(sys.argv[1]))" "$OUT/fields.ppm" "$2" ;;
  program)
    main="$2"; prog="$3"; shift 3
    mcs -langversion:7.2 -nowarn:0219,0414,0649,0169,0162 -out:"$OUT/$main.exe" -main:$main $REFS $CORE $ART $FAKES "$prog" 2>&1 | grep error | head
    (cd "$OUT" && mono "$main.exe" "$@") ;;
  *) sed -n 2,14p "$0" ;;
esac
