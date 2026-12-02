#!/bin/bash
# PROTOTYPE helper (host): shot.sh <out.png> -> a screenshot of reparo-win's console
t=$(mktemp --suffix .ppm); virsh -c qemu:///session screenshot reparo-win $t >/dev/null && python3 -c "from PIL import Image; import sys; Image.open(sys.argv[1]).save(sys.argv[2])" $t "$1"; rm -f $t
