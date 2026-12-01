#!/bin/bash
# PROTOTYPE helper (host): publish82.sh <version>  -> pack Proto82Orchestrator on reparo-win, upload it to the tenant, point the Shared process at it
V=$(dirname "$0"); G='C:\Users\reparo\UiPath\reparo\proto48'; S=${SCRATCH:?}; VER=$1
$V/put.sh $V/pack82.ps1 "$G\\vm\\pack82.ps1" >/dev/null
$V/gexec.sh "Set-Content $G\\ver82.txt '$VER'; & C:\\Users\\reparo\\UiPath\\reparo\\console.ps1 -Script $G\\vm\\pack82.ps1 -TimeoutSec 240" 270 | grep -i 'PackagePath\|error'
$V/get.sh "$G\\feed82\\Proto82Orchestrator.$VER.nupkg" $S/p82.nupkg
D=/home/antonio/.t3/userdata/secrets/files; ORG=$(cat $D/99ff1f829f559171516ebd08490894db); $S/or.sh GET /odata/Folders >/dev/null
curl -s -X POST "https://cloud.uipath.com/$ORG/DefaultTenant/orchestrator_/odata/Processes/UiPath.Server.Configuration.OData.UploadPackage" -H "Authorization: Bearer $(cat $S/.tok)" -H "X-UIPATH-OrganizationUnitId: 307162" -F "file=@$S/p82.nupkg;filename=Proto82Orchestrator.$VER.nupkg" | grep -o '"Status":"[^"]*"'
$S/or.sh POST "/odata/Releases(151754)/UiPath.Server.Configuration.OData.UpdateToSpecificPackageVersion" "{\"packageVersion\":\"$VER\"}" 307162 | tail -1
