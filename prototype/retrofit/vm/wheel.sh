#!/bin/bash
# PROTOTYPE helper (host): wheel.sh <x> <y> <n> [up] -> scroll the mouse wheel n notches at x,y
V="virsh -c qemu:///session"; x=$(($1*32767/1920)); y=$(($2*32767/1080)); b=wheel-${4:-down}
$V qemu-monitor-command reparo-win "{\"execute\":\"input-send-event\",\"arguments\":{\"events\":[{\"type\":\"abs\",\"data\":{\"axis\":\"x\",\"value\":$x}},{\"type\":\"abs\",\"data\":{\"axis\":\"y\",\"value\":$y}}]}}" >/dev/null
for i in $(seq 1 $3); do for d in true false; do $V qemu-monitor-command reparo-win "{\"execute\":\"input-send-event\",\"arguments\":{\"events\":[{\"type\":\"btn\",\"data\":{\"down\":$d,\"button\":\"$b\"}}]}}" >/dev/null; done; done
