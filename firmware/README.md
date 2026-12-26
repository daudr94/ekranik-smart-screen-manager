# Custom screen firmware

[Polski](README.pl.md) · [中文](README.zh.md)

**Optional.** Auxel fully supports the factory firmware. This firmware accepts compressed images, so changing a theme takes a fraction of a second instead of about two seconds.

## You do this at your own risk

- **The factory firmware is gone for good.** It cannot be copied from the chip beforehand, and we have no file to restore it from.
- A wrong chip, a different board or a mistake with the wire can leave the screen, or the USB port, dead.
- You may lose your warranty, and the vendor's app may stop working with the screen.
- The authors of Auxel are not liable for any damage. The code comes without warranty (GPL-3.0).

## Does your screen match

Tested on **one** board: Turing Smart Screen 3.5", serial number `USB35INCHIPSV2`, chip **CH552T**, display controller **ILI9488**.

The same product is sold with different boards, and the name shown in Windows does not tell them apart. Open the case and compare with the photo below:

- the largest chip, U1, is marked `CH552T`,
- the board says "Turing Smart Screen" and has two USB-C sockets,
- the parts are laid out the same way, with R4 to the left of U1.

**If anything differs, do not flash it.** This includes CH552G, CH551, CH554, other brands, XuanFang, UsbPCMonitor, Kipye and other sizes. On a different board the wire diagram below may point at the wrong place.

Auxel also looks for an ST7796 display controller, but that has only been tested in a simulator.

## First installation

You need [WCHISPStudio](https://www.wch.cn/downloads/WCHISPTool_Setup_exe.html) (Auxel only uses the driver it installs), two USB-C data cables (one with a USB-A plug) and a short thin wire.

1. Install WCHISPStudio and leave it closed.
2. Unplug the screen, open the case and **unplug the display ribbon**.
3. In Auxel open **Settings → Screen firmware → Custom screen firmware…** (turn on **Advanced** at the bottom left), tick the consent and press **Install to the screen**. Auxel now waits for up to 5 minutes.
4. Connect as in the picture. Hold the wire on the right end of R4 and on one of the two **middle** contacts of the loose plug, then plug the normal cable into the computer. Remove the wire after about a second.

![Where to touch](boot-en.jpg)

5. Auxel checks the chip, installs the firmware and shows the result. If it keeps waiting, unplug the cable and try the other middle contact. Never touch the outer contacts.
6. Unplug **both** cables, plug the ribbon back in and connect the screen. Auxel detects the display, which takes up to two minutes. If the screen stays black, press **Recognise display** in **Settings → Screen**.
7. If the colours look wrong, try the other colour sets in **Settings → Screen firmware**. Close the case once everything works.

### If Auxel cannot do it

Save the firmware file from the same window (it is [auxel-ekran.hex](auxel-ekran.hex)), close Auxel and use WCHISPStudio: choose **E8051 USB MCUs**, set the options below, tick **Automatic Download When Device Connect** and repeat step 4. Wait for **Succeed!**, then untick automatic download.

| Option | Value |
|---|---|
| Chip Serie / Chip Model | CH55x / CH552 |
| Dnld Port | USB |
| Object File1 | the saved file, ticked |
| DataFlash File, other files | unticked |
| **Download Cfg Pin** | **P3.6. Do not change it, or you may lose this way into update mode** |
| Run The Target Program After Download, Clear DataFlash | ticked |
| Everything else | unchanged |

## Later updates

**Do not uninstall WCHISPStudio.** Auxel uses its driver to install updates.

1. Close WCHISPStudio.
2. In Auxel open **Settings → Screen firmware → Custom screen firmware…** (turn on **Advanced** at the bottom left) and press **Install firmware version …**. There is no need to open the case.
3. Do not unplug the screen until Auxel reports the result.

Auxel checks the chip before erasing anything, compares the result with the file and saves a report in `%AppData%\Auxel` (`wgrywanie-….txt`).

**If the new version fails, Auxel goes back by itself** to version 2 ([auxel-ekran-awaryjny.hex](auxel-ekran-awaryjny.hex)), which has been proven on a real screen. Since version 4 the firmware helps with this: if it hangs or cannot connect over USB four times in a row, it enters update mode on its own. You can also press **Go back to the proven version** at any time. The factory firmware cannot be restored.

If that fails, save the firmware file, get WCHISPStudio ready with automatic download and press **Enter update mode** in Auxel. The red message "configuration bits cannot be modified" is normal here. If the firmware does not start at all, the wire method still works.

## For developers

`fw.c` is the firmware, `gen.py` generates its fast loops, `build-firmware.sh` builds it with SDCC. `emu.c` and `test.c` simulate the chip, USB and the display: `./emu fw.ihx 1 125` picks a random board layout and prints `BLEDOW: 0` when there are no errors.

The display lines are pulled up to 3.3 V, while the chip runs on 5 V. The firmware may only pull them to ground or release them, never drive them high.
