# Contributing

Thank you for your interest in the `vlcom` project.

## Target branch

Direct pull requests to the **`test`** branch. The `main` branch is for stable releases and is updated after changes from `test` are accepted.

## Before you start

1. Open an issue describing the change, especially when it concerns the protocol, the safety policy or the `--json` format.
2. Controller writes and control commands require prior discussion; they must go through `SafetyPolicy`.

## Code rules

- .NET 10, C# (`Nullable` enabled). Compiler and analyzer warnings are errors; rules may be disabled only in `.editorconfig`, with a reason.
- Asynchronous methods take a `CancellationToken`; use `ConfigureAwait(false)` in the library.
- Format numbers and text with `CultureInfo.InvariantCulture`; compare strings with an explicit `StringComparison`.
- Code comments are written in English; they explain the reason for a decision and do not repeat the code. Do not refer to other projects in comments.
- A change to the `--json` envelope or to the issue codes requires raising `SchemaVersion` or keeping backward compatibility.
- User-facing text lives in the `.resx` files (`CoreText*.resx`, `CliText*.resx`) in English, German and Polish with identical `{0}` placeholders; the resource parity test checks this. Command names, option names, issue codes and JSON property names are not translated.

## Tests

```powershell
dotnet build -c Release
dotnet test -c Release
```

Tests must not connect to real controllers or to external networks. The end-to-end tests use an in-process server on `127.0.0.1`.

## Sensitive data

Do not put into commits or issues: passwords, tokens, real IP addresses and host names, controller serial numbers, traffic captures from production installations. In examples use `127.0.0.1` and the `sim` target.

## Commit messages

Short, in the imperative mood, describing the reason for the change.
