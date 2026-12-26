#!/bin/bash
# Kompilacja: Linux z Monem (apt install mono-complete). Biblioteki w lib/, czcionki w fonts/.
cd "$(dirname "$0")"; OUT="${1:-Auxel}" # nazwa pliku i programu; "Ekranik" tylko dla wersji przejściowej
R=""; for f in fonts/*.ttf lib/*.dll sterownik/*.exe emoji/emoji.bin jezyki/jezyki.tsv fps/PresentMon.exe logo/logo.png auxel.ico; do R="$R -res:$f,$(basename $f)"; done
# Biblioteki wzorcowe .NET Framework 4.7.2: te same miejsca typów co w Windows (zwykłe biblioteki Mono różnią się).
R="$R -res:firmware/auxel-ekran.hex,auxel-ekran.hex -res:firmware/auxel-ekran-awaryjny.hex,auxel-ekran-awaryjny.hex"
A=/usr/lib/mono/4.7.2-api
mcs -nostdlib -noconfig -langversion:7.2 -optimize+ -target:winexe -platform:x64 -win32icon:auxel.ico -out:$OUT.exe $R \
  -r:lib/LibreHardwareMonitorLib.dll -r:$A/mscorlib.dll,$A/System.dll,$A/System.Core.dll,$A/System.Drawing.dll,$A/System.Windows.Forms.dll,$A/System.Xml.dll,$A/System.IO.Compression.dll,$A/System.IO.Compression.FileSystem.dll src/*.cs
