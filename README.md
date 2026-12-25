# Ekranik

Program na Windows 11 do ekranu Turing Smart Screen 3,5" (USB). Pokazuje obciążenie i temperatury podzespołów, zegar, pogodę, kalendarz, muzykę, zdjęcia oraz nowe wiadomości z Messengera, Slacka i Discorda. Motywy układa się myszą w edytorze.

![Okno programu](obrazy/okno.png)

![Motywy](obrazy/motywy.png)

## Instalacja

1. Pobierz plik `Ekranik-….exe` z folderu [aktualizacja](aktualizacja).
2. Zamknij program producenta ekranu, bo port może zajmować tylko jeden program.
3. Uruchom pobrany plik. Windows może ostrzec przed nieznanym wydawcą, bo program nie ma płatnego podpisu cyfrowego.

Kolejne wersje program znajduje sam i pyta, czy je zainstalować. Szczegóły są w pliku [CZYTAJ.txt](CZYTAJ.txt).

## Budowanie

Linux z Monem 6.8 (`apt install mono-complete`):

```
./build.sh
```

## Nowa wersja

1. Zmień numer `AssemblyVersion` w `src/Main.cs` i uruchom `./build.sh`.
2. Uruchom `./wydaj.sh . "Co się zmieniło"`.
3. Wyślij zmiany na gałąź `main`. Programy użytkowników sprawdzają `aktualizacja/wersja.json` co 12 godzin.

## Licencje

Kod: GPL-3.0 (plik `LICENSE`). Biblioteki, czcionki, emoji i sterownik mają własne licencje, opisane w `LICENCJE.txt`. Emoji: Twemoji, CC BY 4.0.
