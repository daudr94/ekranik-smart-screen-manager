<img src="logo/auxel.png" width="112" alt="Auxel logo">

# Auxel

*Auxiliary + pixel.* A Windows 11 app for the Turing Smart Screen 3.5" (USB). It shows hardware load and temperatures, clock, weather, calendar, music, photos and new messages from Messenger, Slack and Discord. Themes are arranged with the mouse in a built-in editor. Languages: English, 中文, Polski.

![Auxel window](obrazy/window.png)

The built-in Neon template: six themes that switch by game, message, music, time of day and rotation. Open it and press Demo to see them all:

![Neon city theme](obrazy/neon.png)

Four more ready-made sets, each with six themes and four colour variants: Glass, Terminal, Synthwave and Gauges:

![Glass, Terminal, Synthwave and Gauges](obrazy/zestawy.png)

**Motion and style.** Every element has its own settings: smooth values, rolling or flip digits, pulsing warnings, running light, glint, breathing, typewriter and decrypt text, gradients, shadow, outline, colours from the album cover, theme entrance and conditions for when it is visible. There is also a gauge with a needle, charts with up to three lines and an audio spectrum. Settings let you limit or turn off animations, dim the screen at night, blank it when you are away, add your own readings from a file or URL, save history to CSV and make a backup.

**Make your own.** The theme wizard builds a theme from a style, an orientation and the things you want to show. The block library holds 72 ready-made parts taken from the built-in themes; a block takes on your theme's colours and is made of ordinary elements, so you can change every part. Save your own blocks and palettes, and share blocks as files. Every built-in theme has a landscape and a portrait layout, and both are kept separately.

**Install:** download `Auxel-….exe` from the [aktualizacja](aktualizacja) folder (`Ekranik-….exe` is only a bridge from older versions), close the vendor's app, and run the file. Windows may warn about an unknown publisher because the app has no paid signature. Later versions are found by the app, which asks before installing them.

**Optional: faster screen firmware.** Auxel works with the factory firmware. For boards with the CH552T chip there is also our own firmware, which changes themes in a fraction of a second. It permanently replaces the factory one and you install it at your own risk: [read the guide first](firmware/README.md).

Translations are in [jezyki/jezyki.tsv](jezyki/jezyki.tsv).

---

Auxel recognizes games installed from Steam, Epic Games, GOG, Ubisoft and Xbox, and can show the FPS of the game you are playing. Frames are counted by the bundled, unmodified [PresentMon](https://github.com/GameTechDev/PresentMon) from Intel (MIT).

A welcome screen appears when Auxel starts and a goodbye screen when it exits or the PC shuts down. Every style has its own animated pair, and Auxel picks the one that matches the theme on the screen. You can also link any pair, built-in or your own, to a single theme, a whole set or everything: on the Theme tab under Start and exit, in the set window, or in the panel of the welcome theme itself. They are ordinary themes in the Start and exit folder, so every part can be edited.

![Start and exit screens](obrazy/start.png)

## Po polsku

Program na Windows 11 do ekranu Turing Smart Screen 3,5" (USB). Pokazuje obciążenie i temperatury podzespołów, zegar, pogodę, kalendarz, muzykę, zdjęcia oraz nowe wiadomości z Messengera, Slacka i Discorda. Motywy układa się myszą w edytorze.

![Okno programu](obrazy/okno.png)

![Motywy](obrazy/motywy.png)

Oprócz zestawu Neon są cztery kolejne: Szkło, Terminal, Synthwave i Zegary. Każdy ma sześć motywów i cztery warianty kolorów.

![Szkło, Terminal, Synthwave i Zegary](obrazy/zestawy.png)

## Instalacja

1. Pobierz plik `Auxel-….exe` (`Ekranik-….exe` to tylko przejście ze starszych wersji) z folderu [aktualizacja](aktualizacja).
2. Zamknij program producenta ekranu, bo port może zajmować tylko jeden program.
3. Uruchom pobrany plik. Windows może ostrzec przed nieznanym wydawcą, bo program nie ma płatnego podpisu cyfrowego.

Kolejne wersje program znajduje sam i pyta, czy je zainstalować. Szczegóły są w pliku [CZYTAJ.txt](CZYTAJ.txt).

## Własny program ekranu (nieobowiązkowy)

Auxel działa z fabrycznym programem ekranu. Dla płytek z układem CH552T jest też nasz program, który zmienia motywy w ułamku sekundy. Zastępuje fabryczny na stałe i wgrywasz go na własne ryzyko: [najpierw przeczytaj instrukcję](firmware/README.pl.md).

## Budowanie

Linux z Monem 6.8 (`apt install mono-complete`):

```
./build.sh
```

## Nowa wersja

1. Zmień numer `AssemblyVersion` w `src/Main.cs` i uruchom `./build.sh`.
2. Uruchom `./wydaj.sh . "Co się zmieniło" "What changed" "更新内容"`.
3. Wyślij zmiany na gałąź `main`. Programy użytkowników sprawdzają `aktualizacja/auxel.json` co 12 godzin.

## Dawna nazwa

Do wersji 1.29 program nazywał się Ekranik. Od 2.0 ustawienia, motywy i start z Windows przenoszą się same, a stary folder `%AppData%\Ekranik` zostaje jako kopia. Pliki `aktualizacja/wersja.json` i `aktualizacja/Ekranik-2.0.0.0.exe` muszą zostać w repozytorium, bo korzystają z nich wersje 1.x.

## Licencje

Kod: GPL-3.0 (plik `LICENSE`). Biblioteki, czcionki, emoji i sterownik mają własne licencje, opisane w `LICENCJE.txt`. Emoji: Twemoji, CC BY 4.0.
