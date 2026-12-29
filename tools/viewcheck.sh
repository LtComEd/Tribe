#!/bin/bash
# Do the view files that no other tool compiles fit the Core code? Compiles
# them against stand-ins for Unity (ViewStub.cs). Finds wrong names and types,
# which `mcs --parse` does not. Add a file here when hudcheck.sh and
# preview.sh don't compile it.
REPO=${REPO:-/home/claude/tribe}; T=$(cd "$(dirname "$0")" && pwd); cd "$REPO" || exit 1
mcs -langversion:7.2 -target:library -nowarn:0067,0649,0169,0414 -out:/tmp/viewcheck.dll -r:System.Runtime.Serialization -r:System.Core \
  $(find Assets/Scripts/Core -name "*.cs") "$T/ViewStub.cs" $(find Assets/Scripts -name SimulationManager.cs) \
  Assets/Scripts/World/FoeView.cs Assets/Scripts/Characters/CharacterVisuals.cs Assets/Scripts/Characters/CharacterController2D.cs && echo "views ok"
