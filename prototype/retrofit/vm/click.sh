#!/bin/bash
# PROTOTYPE helper (host): click.sh <x> <y> [double] -> a left click at screen pixel x,y (1920x1080) on reparo-win's console
V="virsh -c qemu:///session"; x=$(($1*32767/1920)); y=$(($2*32767/1080))
ev() { $V qemu-monitor-command reparo-win "{\"execute\":\"input-send-event\",\"arguments\":{\"events\":[$1]}}" >/dev/null; }
ev "{\"type\":\"abs\",\"data\":{\"axis\":\"x\",\"value\":$x}},{\"type\":\"abs\",\"data\":{\"axis\":\"y\",\"value\":$y}}"
for i in $(seq 1 $([ "$3" = double ] && echo 2 || echo 1)); do
  ev '{"type":"btn","data":{"down":true,"button":"'"${BTN:-left}"'"}}'; ev '{"type":"btn","data":{"down":false,"button":"'"${BTN:-left}"'"}}'
done
