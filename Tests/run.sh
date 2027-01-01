#!/bin/bash
# Linux counterpart of Run.ps1: builds each test suite with Mono's mcs and runs it.
# Usage: Tests/run.sh [suite ...]   (no arguments: all suites). Needs mono-complete.
cd "$(dirname "$0")/.." || exit 1
R=Assets/FoE/Runtime;out=$(mktemp -d);rc=0
for t in ${@:-SettlementTests DefenseTests RealmTests TechTests DiplomacyTests BronzeTests BotTests HarbourTests Verify SessionTests}; do
 case $t in
  Verify|SessionTests) files="$R/Valley.cs $R/TerrainPlan.cs $R/Session.cs $R/LocalHost.cs";;
  *) files="$R/Valley.cs $R/TerrainPlan.cs $R/Session.cs $R/Settlement.cs $R/Realm.cs $R/Progression.cs $R/Landforms.cs";;
 esac
 mcs -optimize+ -nowarn:0169,0414,0649,0219,0162 -out:$out/$t.exe $files Tests/$t.cs 2>&1 | grep -v "warning CS"
 res=$(timeout 600 mono $out/$t.exe 2>&1);r=$?
 if [ $r -eq 0 ]; then echo "PASS $t"; else echo "FAIL $t"; echo "$res" | tail -8; rc=1; fi
done
rm -rf "$out";exit $rc
