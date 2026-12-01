#!/bin/bash
# PROTOTYPE helper (host): go82.sh "<mode>"  -> write mode82.txt and start the attended Orchestrator job on reparo-win
V=$(dirname "$0"); G='C:\Users\reparo\UiPath\reparo\proto48'
$V/put.sh $V/start82.ps1 "$G\\vm\\start82.ps1" >/dev/null
$V/gexec.sh "Set-Content $G\\mode82.txt '$1'; & C:\\Users\\reparo\\UiPath\\reparo\\console.ps1 -Script $G\\vm\\start82.ps1 -TimeoutSec 30" 60 | grep -v '^$'
