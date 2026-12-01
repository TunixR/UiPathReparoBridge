#!/bin/bash
# PROTOTYPE helper (host), ReparoHome#82: copy the probe sources and scripts to reparo-win, then build and make the project.
V=$(dirname "$0"); D=$(cd "$V/.." && pwd); G='C:\Users\reparo\UiPath\reparo\proto48'
$V/gexec.sh "New-Item -ItemType Directory -Force '$G\\Bridge82','$G\\Process82','$G\\vm' | Out-Null" > /dev/null
for f in $D/Bridge/*; do $V/put.sh $f "$G\\Bridge82\\$(basename $f)"; done
for f in $D/Process/*.xaml; do $V/put.sh $f "$G\\Process82\\$(basename $f)"; done
for f in setup82.ps1 pack82.ps1 build-env.ps1; do $V/put.sh $V/$f "$G\\vm\\$f"; done
$V/gexec.sh "& '$G\\vm\\setup82.ps1'" 400
