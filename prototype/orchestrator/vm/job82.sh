#!/bin/bash
# PROTOTYPE helper (host): job82.sh  -> id, state and info of the newest Proto82Orchestrator job in Shared
S=${SCRATCH:?}
$S/or.sh GET "/odata/Jobs?\$filter=ReleaseName%20eq%20'Proto82Orchestrator'&\$orderby=Id%20desc&\$top=1&\$select=Id,Key,State,Info,StartTime,EndTime" "" 307162 | head -1 | python3 -c 'import json,sys; j=json.load(sys.stdin)["value"][0]; print(j["Id"], j["State"], j["StartTime"], j["EndTime"], "|", (j["Info"] or "")[:300].replace("\r\n"," / "))'
