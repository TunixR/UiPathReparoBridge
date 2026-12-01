#!/bin/bash
# PROTOTYPE helper (host), ReparoHome#77: copy the probe sources and scripts to reparo-win, then build and make the project.
V=$(dirname "$0"); D=$(cd "$V/.." && pwd); G='C:\Users\reparo\UiPath\reparo\proto48'
$V/gexec.sh "New-Item -ItemType Directory -Force '$G\\Bridge77','$G\\Process77','$G\\vm','$G\\feed77' | Out-Null" > /dev/null
for f in $D/Bridge/*; do $V/put.sh $f "$G\\Bridge77\\$(basename $f)"; done
for f in $D/Process/*.xaml; do $V/put.sh $f "$G\\Process77\\$(basename $f)"; done
for f in run77.ps1 find-settings.ps1 setup77.ps1; do $V/put.sh $V/$f "$G\\vm\\$f"; done
$V/gexec.sh "& '$G\\vm\\setup77.ps1'" 300
