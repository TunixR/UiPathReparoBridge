#!/bin/bash
# PROTOTYPE helper (host), ReparoHome#84: copy the Bridge and the retrofit sources to reparo-win, build the CLI; -Bridge also packs the Bridge.
V=$(dirname "$0"); D=$(cd "$V/.." && pwd); G='C:\Users\reparo\UiPath\reparo\proto48'
$V/gexec.sh "New-Item -ItemType Directory -Force '$G\\p84\\Bridge','$G\\p84\\Retrofit\\Cli','$G\\vm' | Out-Null; Remove-Item '$G\\p84\\Bridge\\*.cs','$G\\p84\\Retrofit\\*.cs' -ErrorAction SilentlyContinue" > /dev/null
for f in $D/Bridge/*; do $V/put.sh $f "$G\\p84\\Bridge\\$(basename $f)" >/dev/null; done
$V/put.sh $D/Retrofit/Retrofitter.cs "$G\\p84\\Retrofit\\Retrofitter.cs" >/dev/null
for f in $D/Retrofit/Cli/*; do $V/put.sh $f "$G\\p84\\Retrofit\\Cli\\$(basename $f)" >/dev/null; done
for f in $V/*.ps1; do $V/put.sh $f "$G\\vm\\$(basename $f)" >/dev/null; done
$V/gexec.sh "& '$G\\vm\\build84.ps1' $1" 400
