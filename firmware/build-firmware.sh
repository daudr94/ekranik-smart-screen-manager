#!/bin/bash
# SDCC (apt install sdcc). Wynik: fw.ihx. Symulator: ./emu fw.ihx 1 125 (numer losowanej plytki, co ile us komputer ponawia)
cd "$(dirname "$0")"; python3 gen.py; sdas8051 -plosgff hot.asm; sdcc -mmcs51 --model-small --opt-code-speed --xram-loc 0x0300 --xram-size 0x0100 --code-size 0x3800 -c fw.c 2>&1 | grep -i "warn\|err"; sdcc -mmcs51 --model-small --xram-loc 0x0300 --xram-size 0x0100 --code-size 0x3800 fw.rel hot.rel -o fw.ihx; grep "ROM/EPR\|Stack st" fw.mem; gcc -O2 -w -o emu emu.c
