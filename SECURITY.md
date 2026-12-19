# Polityka bezpieczeństwa

## Zgłaszanie podatności

Nie zgłaszaj podatności w publicznym issue. Użyj prywatnego zgłoszenia w GitHub (Security > Report a vulnerability). Jeśli ta opcja jest niedostępna, otwórz issue z samym stwierdzeniem, że masz zgłoszenie dotyczące bezpieczeństwa, bez szczegółów technicznych; opiekun skontaktuje się z Tobą prywatnie.

W zgłoszeniu podaj: wersję `vlcom`, opis problemu, kroki odtworzenia i wpływ. Odpowiedź potwierdzająca powinna nastąpić w ciągu 7 dni.

## Wspierane wersje

Wersje rozwojowe (`0.x`, alpha/beta): poprawki trafiają do najnowszej wersji z gałęzi `test` i `main`.

## Zasady projektu

- Narzędzie komunikuje się ze sterownikami przemysłowymi. Domyślnie wykonuje wyłącznie odczyty.
- Zapis i sterowanie wymagają jawnych flag oraz zgody w konfiguracji celu; cel ad hoc nigdy nie zapisuje.
- Nie przechowujemy haseł, kluczy ani tokenów w kodzie ani w repozytorium. Konfiguracja lokalna (`appsettings.Local.json`) jest wyłączona z repozytorium.
- Protokół PCOM nie ma uwierzytelniania ani szyfrowania. Nie wystawiaj portu 20256 do internetu; używaj odseparowanej sieci przemysłowej lub tunelu VPN.
- Nie dołączaj do zgłoszeń ani issue adresów IP, nazw hostów, numerów seryjnych ani zrzutów z prawdziwych instalacji.
