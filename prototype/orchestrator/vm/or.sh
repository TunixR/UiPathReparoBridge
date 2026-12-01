#!/bin/bash
# PROTOTYPE helper (host), ReparoHome#82: call Orchestrator REST with the External Application from the secrets files (never committed).
# usage: or.sh METHOD PATH [json-body] [folderId]
D=/home/antonio/.t3/userdata/secrets/files
ORG=$(cat $D/99ff1f829f559171516ebd08490894db); TEN=DefaultTenant
TOKF=/tmp/claude-1000/-home-antonio-Code-ReparoHome/db708d12-3810-404e-bfda-e9a31734678b/scratchpad/.tok
if [ ! -s $TOKF ] || [ $(( $(date +%s) - $(stat -c %Y $TOKF) )) -gt 3000 ]; then
  curl -s -X POST "https://cloud.uipath.com/$ORG/identity_/connect/token" \
   --data-urlencode grant_type=client_credentials \
   --data-urlencode client_id@$D/83bef86057d80ac7eefebd5d859fd609 \
   --data-urlencode client_secret@$D/95b4bf276d9175911320160464ac9e50 \
   --data-urlencode "scope=OR.Jobs OR.Execution OR.Folders OR.Queues OR.Robots.Read OR.Machines.Read OR.Monitoring.Read" | jq -r '.access_token // empty' > $TOKF
  [ -s $TOKF ] || { echo "token failed"; exit 1; }
fi
M=$1; P=$2; B=$3; F=$4
H=(-H "Authorization: Bearer $(cat $TOKF)" -H "Content-Type: application/json")
[ -n "$F" ] && H+=(-H "X-UIPATH-OrganizationUnitId: $F")
if [ -n "$B" ]; then curl -s -w "\nHTTP %{http_code}\n" -X $M "https://cloud.uipath.com/$ORG/$TEN/orchestrator_$P" "${H[@]}" -d "$B"
else curl -s -w "\nHTTP %{http_code}\n" -X $M "https://cloud.uipath.com/$ORG/$TEN/orchestrator_$P" "${H[@]}"; fi
