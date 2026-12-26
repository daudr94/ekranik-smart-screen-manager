# Własny program ekranu

[English](README.md) · [中文](README.zh.md)

**To nieobowiązkowe.** Auxel w pełni obsługuje fabryczny program. Nasz przyjmuje skompresowany obraz, więc zmiana motywu trwa ułamek sekundy zamiast około dwóch sekund.

## Robisz to na własne ryzyko

- **Fabryczny program znika na zawsze.** Nie da się go wcześniej skopiować z układu, a my nie mamy pliku, z którego można by go przywrócić.
- Zły układ, inna płytka albo pomyłka z przewodem mogą uszkodzić ekran lub port USB.
- Możesz stracić gwarancję, a program producenta może przestać działać z ekranem.
- Autorzy Auxela nie odpowiadają za uszkodzenia. Kod jest udostępniony bez gwarancji (GPL-3.0).

## Czy Twój ekran pasuje

Sprawdziliśmy to na **jednej** płytce: Turing Smart Screen 3,5", numer seryjny `USB35INCHIPSV2`, układ **CH552T**, sterownik wyświetlacza **ILI9488**.

Ten sam produkt jest sprzedawany z różnymi płytkami, a nazwa widoczna w Windows ich nie odróżnia. Otwórz obudowę i porównaj ze zdjęciem niżej:

- na największym układzie U1 jest napis `CH552T`,
- na płytce jest napis „Turing Smart Screen” i dwa gniazda USB-C,
- elementy leżą tak samo, a R4 jest na lewo od U1.

**Jeśli coś się różni, nie wgrywaj.** Dotyczy to też układów CH552G, CH551 i CH554, innych marek, ekranów XuanFang, UsbPCMonitor i Kipye oraz innych rozmiarów. Na innej płytce rysunek z przewodem może wskazywać złe miejsce.

Auxel rozpoznaje też sterownik ST7796, ale to sprawdziliśmy tylko w symulatorze.

## Pierwsze wgranie

Potrzebujesz [WCHISPStudio](https://www.wch.cn/downloads/WCHISPTool_Setup_exe.html) (Auxel korzysta tylko ze sterownika, który się z nim instaluje), dwóch kabli USB-C do danych (jeden z wtyczką USB-A) i krótkiego, cienkiego przewodu.

1. Zainstaluj WCHISPStudio i zostaw je zamknięte.
2. Odłącz ekran, otwórz obudowę i **wypnij taśmę wyświetlacza**.
3. W Auxelu otwórz **Ustawienia → Program ekranu → Własny program ekranu…** (włącz **Zaawansowane** w lewym dolnym rogu), zaznacz zgodę i kliknij **Wgraj do ekranu**. Auxel czeka teraz do 5 minut.
4. Połącz wszystko jak na rysunku. Trzymaj przewód na prawym końcu R4 i na jednym z dwóch **środkowych** styków luźnej wtyczki, a potem podłącz zwykły kabel do komputera. Po około sekundzie zabierz przewód.

![Gdzie dotknąć](boot-pl.jpg)

5. Auxel sprawdzi układ, wgra program i pokaże wynik. Jeśli nadal czeka, odłącz kabel i spróbuj z drugim środkowym stykiem. Skrajnych styków nie dotykaj nigdy.
6. Odłącz **oba** kable, wepnij taśmę i podłącz ekran. Auxel rozpozna wyświetlacz, to potrwa do dwóch minut. Jeśli ekran zostaje czarny, kliknij **Rozpoznaj wyświetlacz** w **Ustawienia → Ekran**.
7. Jeśli kolory są złe, wypróbuj inne zestawy barw w **Ustawienia → Program ekranu**. Obudowę złóż, gdy wszystko działa.

### Gdyby Auxel nie dał rady

Zapisz plik programu z tego samego okna (to [auxel-ekran.hex](auxel-ekran.hex)), zamknij Auxel i użyj WCHISPStudio: wybierz **E8051 USB MCUs**, ustaw opcje z tabeli, zaznacz **Automatic Download When Device Connect** i powtórz krok 4. Poczekaj na **Succeed!**, a potem odznacz automatyczne wgrywanie.

| Opcja | Wartość |
|---|---|
| Chip Serie / Chip Model | CH55x / CH552 |
| Dnld Port | USB |
| Object File1 | zapisany plik, zaznaczony |
| DataFlash File i pozostałe pliki | niezaznaczone |
| **Download Cfg Pin** | **P3.6. Nie zmieniaj, bo możesz stracić to wejście w tryb wgrywania** |
| Run The Target Program After Download, Clear DataFlash | zaznaczone |
| Cała reszta | bez zmian |

## Kolejne wersje

**Nie odinstalowuj WCHISPStudio.** Auxel korzysta z jego sterownika przy aktualizacjach.

1. Zamknij WCHISPStudio.
2. W Auxelu otwórz **Ustawienia → Program ekranu → Własny program ekranu…** (włącz **Zaawansowane** w lewym dolnym rogu) i kliknij **Wgraj program numer …**. Obudowy nie trzeba otwierać.
3. Nie odłączaj ekranu, dopóki Auxel nie pokaże wyniku.

Auxel sprawdza układ, zanim cokolwiek skasuje, porównuje zapis z plikiem i zapisuje raport w `%AppData%\Auxel` (`wgrywanie-….txt`).

**Jeśli nowa wersja zawiedzie, Auxel sam wraca** do wersji 2 ([auxel-ekran-awaryjny.hex](auxel-ekran-awaryjny.hex)), sprawdzonej na prawdziwym ekranie. Od wersji 4 pomaga w tym sam program: jeśli cztery razy z rzędu się zawiesi albo nie połączy przez USB, przechodzi w tryb wgrywania. W każdej chwili możesz też kliknąć **Przywróć pewną wersję**. Fabrycznego programu przywrócić się nie da.

Jeśli to się nie uda, zapisz plik programu, przygotuj WCHISPStudio z automatycznym wgrywaniem i kliknij w Auxelu **Przejdź w tryb wgrywania**. Czerwony komunikat „configuration bits cannot be modified” jest wtedy normalny. Gdyby program w ogóle nie wstał, sposób z przewodem nadal działa.

## Dla programistów

`fw.c` to program, `gen.py` tworzy jego najszybsze pętle, a `build-firmware.sh` buduje całość w SDCC. `emu.c` i `test.c` udają układ, USB i wyświetlacz: `./emu fw.ihx 1 125` losuje płytkę i kończy się napisem `BLEDOW: 0`, gdy wszystko się zgadza.

Linie wyświetlacza są podciągnięte do 3,3 V, a układ pracuje na 5 V. Program może je tylko zwierać do masy albo puszczać, nigdy nie podawać na nie stanu wysokiego.
