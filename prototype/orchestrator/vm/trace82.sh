#!/bin/bash
# PROTOTYPE helper (host): print the probe's trace and the robot's console output
V=$(dirname "$0"); G='C:\Users\reparo\UiPath\reparo\proto48'
$V/gexec.sh "Get-Content $G\\trace82.log -ErrorAction SilentlyContinue; '--- robot'; Get-Content $G\\robot82.out -ErrorAction SilentlyContinue | Select -Last 15" 30 | grep -v '^$'
