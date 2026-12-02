#!/bin/bash
# PROTOTYPE helper (host), ReparoHome#83: generate the workflow files, copy them to reparo-win and (re)make the project.
V=$(dirname "$0"); D=$(cd "$V/.." && pwd); G='C:\Users\reparo\UiPath\reparo\proto48'; T=$(mktemp -d)
python3 $D/Process/gen83.py $D/Process/header.xaml $T || exit 1
$V/gexec.sh "New-Item -ItemType Directory -Force '$G\\Process83' | Out-Null" >/dev/null
for f in $T/*.xaml; do $V/put.sh $f "$G\\Process83\\$(basename $f)" >/dev/null; done
for f in $V/*.ps1; do $V/put.sh $f "$G\\vm\\$(basename $f)" >/dev/null; done
$V/gexec.sh "& '$G\\vm\\setup83.ps1'" 120
