#!/bin/bash
# Przygotowuje pliki aktualizacji z gotowego Ekranik.exe:  ./wydaj.sh folder_repo "Co nowego" "What's new" "更新内容"
set -e; [ $# -eq 4 ] || { echo "Podaj folder repo i opis zmian w trzech językach: polski, angielski, chiński"; exit 1; }
cd "$(dirname "$0")"; D="$1/aktualizacja"; mkdir -p "$D"
V=$(grep -oP 'AssemblyVersion\("\K[0-9.]+' src/Main.cs); F="Ekranik-$V.exe"
# poprzednia wersja zostaje, bo ktoś może mieć jeszcze jej opis z pamięci GitHuba
ls "$D"/Ekranik-*.exe 2>/dev/null | grep -v "/$F$" | sort -V | head -n -1 | xargs -r rm -f; cp Ekranik.exe "$D/$F"
V="$V" F="$F" PL="$2" EN="$3" ZH="$4" python3 - "$D" <<'P'
import sys,os,json,hashlib
e=os.environ;d=sys.argv[1];b=open(d+'/'+e['F'],'rb').read()
json.dump({'wersja':e['V'],'plik':e['F'],'sha256':hashlib.sha256(b).hexdigest(),'rozmiar':len(b),'zmiany':e['PL'],'zmiany_en':e['EN'],'zmiany_zh':e['ZH']},open(d+'/wersja.json','w'),ensure_ascii=False,indent=2)
P
