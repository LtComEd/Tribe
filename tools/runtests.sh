#!/bin/bash
# Build Core + tests with mono's mcs and run them with NUnit 2.6.
#   runtests.sh [nunit args] [max lines] [grep pattern]
#   runtests.sh                                         # whole suite, summary + failures
#   runtests.sh "-run:TribeGame.Core.Tests.Modules"     # one namespace / fixture / test
#   runtests.sh "-run:X" 40 "^Q|Tests run"              # show diagnostic "Q" lines
# REPO defaults to /home/claude/tribe (the clone); OUT to /tmp/tb8.
REPO=${REPO:-/home/claude/tribe}
OUT=${OUT:-/tmp/tb8}
NUNIT=/usr/lib/cli/nunit.framework-2.6.3/nunit.framework.dll
cd "$REPO" || exit 1
mkdir -p "$OUT"
rm -f "$OUT/tests.dll"          # never run a stale dll after a failed build
mcs -langversion:7.2 -target:library -nowarn:0219,0414,0649,0169 -out:"$OUT/tests.dll" \
    -r:$NUNIT -r:System.Runtime.Serialization -r:System.Xml -r:System.Core \
    $(find Assets/Scripts/Core -name "*.cs") $(find Tests -name "*.cs") 2>&1 | grep -E "error" | head -20
[ -f "$OUT/tests.dll" ] || { echo "BUILD FAILED"; exit 1; }
rm -rf "$OUT/Config"; cp -r Assets/Resources/Config "$OUT/"
cd "$OUT" && timeout 1500 nunit-console tests.dll -nologo $1 2>&1 | grep -E "${3:-Tests run|^[0-9]+\) }" -A2 | head -${2:-60}
