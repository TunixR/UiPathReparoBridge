#!/bin/bash
# PROTOTYPE helper (host): go77.sh <xaml|pkg> <label>  -> one console run of Proto77Settings on reparo-win; prints and saves the log
V=$(dirname "$0"); D=$(cd "$V/.." && pwd)
$V/gexec.sh "Set-Content C:\\Users\\reparo\\UiPath\\reparo\\proto48\\current77.txt '$1 $2'; & C:\\Users\\reparo\\UiPath\\reparo\\console.ps1 -Script C:\\Users\\reparo\\UiPath\\reparo\\proto48\\vm\\run77.ps1 -TimeoutSec 240" 270 > /dev/null
$V/get.sh "C:\\Users\\reparo\\UiPath\\reparo\\proto48\\runs77\\$1-$2.log" $D/findings/$1-$2.log && cat $D/findings/$1-$2.log
