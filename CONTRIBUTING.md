# Współtworzenie

Dziękujemy za zainteresowanie projektem `vlcom`.

## Gałąź docelowa

Pull requesty kieruj do gałęzi **`test`**. Gałąź `main` służy do wydań stabilnych i jest aktualizowana po akceptacji zmian z `test`.

## Zanim zaczniesz

1. Otwórz issue opisujące zmianę, zwłaszcza gdy dotyczy protokołu, polityki bezpieczeństwa albo formatu `--json`.
2. Zapisy do sterownika i polecenia sterujące wymagają wcześniejszej dyskusji; muszą przechodzić przez `SafetyPolicy`.

## Zasady kodu

- .NET 10, C# (`Nullable` włączone). Ostrzeżenia kompilatora i analizatorów są błędami; wyłączenia reguł tylko w `.editorconfig` z uzasadnieniem.
- Metody asynchroniczne przyjmują `CancellationToken`; w bibliotece `ConfigureAwait(false)`.
- Formatowanie liczb i tekstu z `CultureInfo.InvariantCulture`; porównania z jawnym `StringComparison`.
- Komentarze w kodzie wyjaśniają powód decyzji, nie powtarzają kodu. Nie odwołuj się w komentarzach do innych projektów.
- Zmiana koperty `--json` lub kodów problemów wymaga podniesienia `SchemaVersion` albo zachowania zgodności wstecznej.

## Testy

```powershell
dotnet build "Unitronics PCOM CLI Test.slnx" -c Release
dotnet test "Unitronics PCOM CLI Test.slnx" -c Release
```

Testy nie mogą łączyć się z prawdziwymi sterownikami ani z siecią zewnętrzną. Do testów end-to-end służy serwer w procesie na `127.0.0.1`.

## Dane wrażliwe

Nie umieszczaj w commitach ani w issue: haseł, tokenów, prawdziwych adresów IP i nazw hostów, numerów seryjnych sterowników, zrzutów ruchu z instalacji produkcyjnych. W przykładach używaj `127.0.0.1` i celu `sim`.

## Wiadomości commitów

Krótkie, w trybie rozkazującym, opisujące powód zmiany.
