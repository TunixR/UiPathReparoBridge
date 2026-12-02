#!/bin/bash
# PROTOTYPE helper (host): key.sh KEY_ESC [KEY_LEFTSHIFT KEY_F8 ...] -> one chord on reparo-win's console
virsh -c qemu:///session send-key reparo-win "$@" >/dev/null
