# vlcom

> **These are the sources of the Windows 7 SP1 and 8.1 file of release `v0.1.0-beta.1`** (`vlcom-0.1.0-beta.1-net48.zip`): the code of that tag, built for **.NET Framework 4.8**. This branch is not developed further. Current work for these systems is on [`compatibility/net48`](../../tree/compatibility/net48).
>
> - Requirements: Windows 7 SP1, 8.1, 10 or 11, 32-bit or 64-bit, with .NET Framework 4.8. Windows 7 SP1 needs the updates KB4490628 and then KB4474419 first.
> - Build with the .NET 10 SDK: `dotnet publish src/Vlcom.Cli/Vlcom.Cli.csproj -c Release -o publish/vlcom-net48`. The result is a folder; `vlcom.exe` does not start without the libraries next to it.
>
> The text below is the README of the release. What it says about `win-x64` packages applies to the .NET 10 version.

`vlcom` to narzędzie wiersza poleceń (.NET 10, C#) do komunikacji PCOM ze sterownikami Unitronics Vision i Samba. Jest przeznaczone zarówno dla ludzi, jak i dla agentów AI: każde polecenie ma stabilną kopertę JSON (`--json`), stałe kody problemów i stałe kody wyjścia.

> Status: **etap E0 (wersja 0.1.0-beta.1)** - szkielet i odczyt. Zapis, sterowanie (RUN/STOP/RESET/INIT), Data Tables i karta SD są zaplanowane na kolejne etapy i nie są jeszcze dostępne.

## Etap E0: polecenia

| Polecenie | Status | Opis |
| :--- | :--- | :--- |
| `capabilities` | implemented | Lista poleceń i operandów z ich statusem (bez połączenia). |
| `targets` | implemented | Cele z konfiguracji i ich uprawnienia (bez połączenia). |
| `id` | unverified | Identyfikacja sterownika. Polecenie `ID` nie występuje w dokumentacji producenta. |
| `read` | implemented | Odczyt operandów PCOM ASCII (MB, MI, ML, MF, DW, SB, SI, SL, SDW, I, O, T, C). |
| `clock` | implemented | Odczyt zegara (RC); pola BCD, kodowanie potwierdzone na sterowniku Vision. |

Status `unverified` oznacza polecenie spoza dokumentacji producenta albo kodowanie niepotwierdzone na sprzęcie. Takie wyniki niosą ostrzeżenie w kopercie JSON.

## Wymagania

- .NET SDK 10 (do budowania). Paczka portable `win-x64` jest samodzielna i nie wymaga zainstalowanego .NET.
- Sterownik Unitronics z włączonym PCOM po TCP (domyślnie port 20256) albo po porcie szeregowym.

## Użycie

```powershell
vlcom capabilities --json
vlcom targets
vlcom id --target sim
vlcom read MI10:5 MB0..15 MF2 --target sim
vlcom read T5.Current C3.Preset --host 127.0.0.1
vlcom read MI0 --host 127.0.0.1 --dry-run
vlcom clock --target sim --trace
```

Adresy operandów: `MI10`, `MI 10`, `MI10..19` (zakres), `MI10:10` (liczność), `T5.Current`, `C3.Preset`. Długie zakresy są dzielone na kolejne zapytania.

### Wybór celu

Dokładnie jedna z opcji: `--target <nazwa>` (z konfiguracji), `--host <adres> [--port N]` (ad hoc TCP) albo `--serial <port> [--baud N]` (ad hoc szeregowo). Dodatkowo `--unit <n>` i `--timeout <ms>`.

Cele definiuje się w `appsettings.Local.json` (poza repozytorium) albo zmiennymi środowiskowymi z prefiksem `VLCOM__`:

```json
{
  "Targets": [
    { "Name": "sim", "Transport": "tcp", "Host": "127.0.0.1", "Port": 20256, "UnitId": 0, "AllowWrite": false }
  ]
}
```

Kolejność źródeł: `appsettings.json`, `appsettings.Local.json`, zmienne `VLCOM__Targets__0__Host` itd. (późniejsze nadpisują wcześniejsze).

### Opcje globalne

`--json` (koperta JSON na stdout), `--dry-run` (pokaż ramki bez wysyłania), `--trace` (ramki TX/RX na stderr), `-h`/`--help`.

### Kody wyjścia

| Kod | Znaczenie |
| :--- | :--- |
| 0 | Sukces |
| 1 | Błędne użycie lub konfiguracja |
| 2 | Błąd komunikacji (limit czasu, połączenie, port) |
| 3 | Błąd protokołu lub sterownika (suma kontrolna, zły UnitID, ramka błędu) |
| 4 | Operacja zablokowana przez politykę bezpieczeństwa |

## Model bezpieczeństwa

- Odczyt jest zawsze dozwolony. W etapie E0 narzędzie **nie wysyła żadnych zapisów ani poleceń sterujących**.
- Zapis (od E2) będzie wymagał flagi `--allow-write` **oraz** celu z konfiguracji z `AllowWrite: true`.
- Sterowanie (RUN/STOP/RESET, wyjścia, operandy systemowe) będzie wymagało dodatkowo `--allow-control` i `AllowControl: true`.
- Inicjalizacja (`init`) będzie wymagała `--confirm-init <nazwa-celu>`.
- Cel ad hoc (`--host`, `--serial`) **nigdy** nie dopuszcza zapisu ani sterowania.
- Zapisy nie są ponawiane; ponawiane są wyłącznie odczyty (idempotentne).
- Polityka (`SafetyPolicy`) istnieje i jest testowana, ale w E0 nie jest jeszcze podpięta do poleceń, bo nie ma poleceń zapisu.

Narzędzie nie przechowuje haseł ani tokenów. Nie wpisuj adresów produkcyjnych do plików w repozytorium; używaj `appsettings.Local.json` (jest w `.gitignore`).

## Budowanie i testy

Polecenia uruchamiaj w katalogu głównym repozytorium (jedyny plik `.slnx` jest wybierany automatycznie).

```powershell
dotnet build -c Release
dotnet test -c Release
dotnet publish src/Vlcom.Cli/Vlcom.Cli.csproj -p:PublishProfile=Portable-win-x64
```

Wynik publikacji: `publish/vlcom-win-x64-portable/vlcom.exe`. Testy end-to-end używają serwera TCP działającego w procesie testowym na `127.0.0.1`; nie łączą się z żadnym sterownikiem.

## Gałęzie

| Gałąź | Przeznaczenie |
| :--- | :--- |
| `test` | Bieżąca praca i wydania testowe (beta). Tutaj trafiają zmiany i pull requesty. |
| `main` | Wydania stabilne, po akceptacji z `test`. |

## Struktura

- `src/Vlcom.Core` - biblioteka: kodek PCOM ASCII, transporty (TCP, szeregowy), operandy, konfiguracja, polityka bezpieczeństwa, koperta wyniku.
- `src/Vlcom.Cli` - plik wykonywalny `vlcom`.
- `tests/Vlcom.Tests` - testy jednostkowe i end-to-end.

## Znane niepewności (do potwierdzenia na sprzęcie)

- Zamiana słów 16-bitowych dotyczy w tablicy operandów tylko MF; dla ML/DW/SL/SDW trzeba to potwierdzić pomiarem.
- Suma kontrolna odpowiedzi jest liczona bez `/A` (dokumentacja liczy sumę bez znacznika początku ramki); dokumentacja nie podaje przykładu odpowiedzi z wartością sumy, więc potwierdza to dopiero pierwszy odczyt ze sterownika.
- Format ramki błędu `/E...` (dokumentacja go nie opisuje).
- Tablica modeli dla polecenia `id` jest niepełna; nieznany model daje wyłącznie dane surowe.

## Licencja

MIT, szczegóły w pliku `LICENSE`.
