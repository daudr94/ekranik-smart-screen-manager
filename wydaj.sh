#!/bin/bash
# Przygotowuje pliki aktualizacji z gotowego Ekranik.exe:  ./wydaj.sh folder_repo "Co nowego"
set -e; cd "$(dirname "$0")"; D="$1/aktualizacja"; mkdir -p "$D"
V=$(grep -oP 'AssemblyVersion\("\K[0-9.]+' src/Main.cs); F="Ekranik-$V.exe"
rm -f "$D"/Ekranik-*.exe; cp Ekranik.exe "$D/$F"
V="$V" F="$F" N="$2" python3 - "$D" <<'P'
import sys,os,json,hashlib
d=sys.argv[1];b=open(d+'/'+os.environ['F'],'rb').read()
json.dump({'wersja':os.environ['V'],'plik':os.environ['F'],'sha256':hashlib.sha256(b).hexdigest(),'rozmiar':len(b),'zmiany':os.environ['N']},open(d+'/wersja.json','w'),ensure_ascii=False,indent=2)
P
