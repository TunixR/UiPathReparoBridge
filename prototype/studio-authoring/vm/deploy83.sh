#!/bin/bash
# PROTOTYPE helper (host), ReparoHome#83: copy the Bridge sources to reparo-win and pack them.
V=$(dirname "$0"); D=$(cd "$V/.." && pwd); G='C:\Users\reparo\UiPath\reparo\proto48'
$V/gexec.sh "New-Item -ItemType Directory -Force '$G\\Bridge83','$G\\vm' | Out-Null; Remove-Item '$G\\Bridge83\\*.cs' -ErrorAction SilentlyContinue" > /dev/null
for f in $D/Bridge/*; do $V/put.sh $f "$G\\Bridge83\\$(basename $f)" >/dev/null; done
for f in $V/*.ps1; do $V/put.sh $f "$G\\vm\\$(basename $f)" >/dev/null; done
$V/gexec.sh "& '$G\\vm\\build83.ps1'" 400
