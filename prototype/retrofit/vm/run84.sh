#!/bin/bash
# PROTOTYPE helper (host), ReparoHome#84: run84.sh <project under p84> <out name> [files...] -> run the retrofit CLI on reparo-win, print its report.
V=$(dirname "$0"); G='C:\Users\reparo\UiPath\reparo\proto48\p84'
p=$1; o=$2; shift 2
$V/gexec.sh "Remove-Item -Recurse -Force '$G\\out\\$o' -ErrorAction SilentlyContinue; & 'C:\\Program Files\\dotnet\\dotnet.exe' '$G\\Retrofit\\bin\\reparo-retrofit.dll' '$G\\$p' $* --out '$G\\out\\$o'" 120
