#!/bin/bash
# One command for a fresh sandbox (Ubuntu): install what is missing, then build and run the tests.
#   tools/setup.sh           # compiler, NUnit, git; then the whole suite
#   tools/setup.sh --art     # also what the art previews need (tools/preview.sh)
# Safe to run again: what is there already is not installed twice.
# Ends with an error if a tool can't be installed or a test fails.
cd "$(dirname "$0")/.." || exit 1
export REPO="$PWD"

packages=""
command -v git           >/dev/null || packages="$packages git"
command -v mcs           >/dev/null || packages="$packages mono-mcs"
command -v mono          >/dev/null || packages="$packages mono-devel"
command -v nunit-console >/dev/null || packages="$packages nunit-console"
[ -f /usr/lib/cli/nunit.framework-2.6.3/nunit.framework.dll ] || packages="$packages libnunit-framework2.6.3-cil"

if [ -n "$packages" ]; then
    echo "Installing:$packages"
    sudo=""; [ "$(id -u)" = 0 ] || sudo="sudo"
    { $sudo apt-get update && $sudo apt-get install -y $packages; } > /tmp/tribe-setup.log 2>&1 \
        || { tail -20 /tmp/tribe-setup.log; echo "INSTALL FAILED (whole log: /tmp/tribe-setup.log)"; exit 1; }
else
    echo "All tools are there."
fi

if [ "$1" = "--art" ] && ! python3 -c "import cv2" 2>/dev/null; then
    echo "Installing: opencv-python-headless"
    pip install --break-system-packages -q opencv-python-headless || { echo "INSTALL FAILED (opencv)"; exit 1; }
fi

echo "Building and testing..."
result="$(tools/runtests.sh)"
echo "$result"
echo "$result" | grep -q "Errors: 0, Failures: 0" || { echo "TESTS FAILED"; exit 1; }
echo "Ready. Compare the test count with claude/STATUS.md."
