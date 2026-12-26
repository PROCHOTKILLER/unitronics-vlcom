# vlcom

`vlcom` is a command-line tool (C#) for PCOM communication with Unitronics Vision and Samba controllers. It is meant for both humans and AI agents: every command has a stable JSON envelope (`--json`), stable issue codes and stable exit codes.

> **This is the compatibility branch for Windows 7 SP1 and 8.1.** It builds the same program for **.NET Framework 4.8**, because .NET 10 does not support these systems. On Windows 10 and 11 use the regular version from the [`main`](../../tree/main) branch. Ready-made packages of both are in the same [release](../../releases) under the same version number; the file for this branch is `vlcom-<version>-net48.zip`.

> Status: **stage E0 (version 0.1.0-beta.2)** - skeleton and read access. Writing, control (RUN/STOP/RESET/INIT), Data Tables and the SD card are planned for later stages and are not available yet.

## Stage E0: commands

| Command | Status | Description |
| :--- | :--- | :--- |
| `capabilities` | implemented | List of commands and operands with their status (no connection). |
| `targets` | implemented | Targets from the configuration and their permissions (no connection). |
| `id` | unverified | Controller identification. The `ID` command does not appear in the manufacturer's documentation. |
| `read` | implemented | PCOM ASCII operand read (MB, MI, ML, MF, DW, SB, SI, SL, SDW, I, O, T, C). |
| `clock` | implemented | Clock read (RC); BCD fields, encoding confirmed on a Vision controller. |

Status `unverified` means a command outside the manufacturer's documentation or an encoding not confirmed on hardware. Such results carry a warning in the JSON envelope.

## Requirements

- **Windows 7 SP1, 8.1, 10 or 11**, 32-bit or 64-bit. Windows 7 without Service Pack 1 and Windows 8.0 are not supported, because .NET Framework 4.8 cannot be installed on them.
- **[.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48)**. Windows 10 from version 1903 and Windows 11 already contain it. Windows 7 SP1 needs the updates KB4490628 and then KB4474419 first, because the newer packages are signed with SHA-2 only. Do not use .NET Framework 4.8.1: it does not support Windows 7 and 8.1.
- A Unitronics controller with PCOM enabled over TCP (default port 20256) or over a serial port.
- To build: the .NET 10 SDK (only as a build tool) on Windows 10 or 11.

Microsoft no longer supports Windows 7 and 8.1. Keep such a computer away from the internet.

> **Status of the tests:** the unit and end-to-end tests run on a current Windows with .NET Framework. A trial run on Windows 7 showed no problems. The program has not been tested on Windows 8.1 yet.

## Usage

```powershell
vlcom capabilities --json
vlcom targets
vlcom id --target sim
vlcom read MI10:5 MB0..15 MF2 --target sim
vlcom read T5.Current C3.Preset --host 127.0.0.1
vlcom read MI0 --host 127.0.0.1 --dry-run
vlcom clock --target sim --trace
```

Operand addresses: `MI10`, `MI 10`, `MI10..19` (range), `MI10:10` (count), `T5.Current`, `C3.Preset`. Long ranges are split into consecutive requests.

### Target selection

Exactly one of: `--target <name>` (from the configuration), `--host <address> [--port N]` (ad hoc TCP) or `--serial <port> [--baud N]` (ad hoc serial). Additionally `--unit <n>` and `--timeout <ms>`.

Targets are defined in `appsettings.Local.json` (outside the repository) or in environment variables with the `VLCOM__` prefix:

```json
{
  "Targets": [
    { "Name": "sim", "Transport": "tcp", "Host": "127.0.0.1", "Port": 20256, "UnitId": 0, "AllowWrite": false }
  ]
}
```

Source order: `appsettings.json`, `appsettings.Local.json`, variables such as `VLCOM__Targets__0__Host` (later sources override earlier ones).

### Global options

`--json` (JSON envelope on stdout), `--dry-run` (show the frames without sending them), `--trace` (TX/RX frames on stderr), `--lang <en|de|pl>` (output language), `-h`/`--help`.

### Language

The tool speaks English, German and Polish (`en`, `de`, `pl`). The language is chosen in this order:

1. the `--lang <en|de|pl>` option (an unsupported code is a usage error, exit code 1);
2. the `VLCOM_LANG` environment variable (an unsupported value is ignored);
3. the system UI language (`de-DE` and `de-AT` give German, `pl-PL` gives Polish);
4. English otherwise.

Only human-readable text is translated: help, messages, table headings and the notes in `capabilities`. Command names, option names, issue codes, exit codes and JSON property names are never translated. The JSON envelope carries the chosen language in the additive `language` field (`schemaVersion` stays 1), and `capabilities` lists the supported codes in `data.languages`. Agents should rely on codes and property names, not on message text.

### Exit codes

| Code | Meaning |
| :--- | :--- |
| 0 | Success |
| 1 | Invalid usage or configuration |
| 2 | Communication error (timeout, connection, port) |
| 3 | Protocol or controller error (checksum, wrong UnitID, error frame) |
| 4 | Operation blocked by the safety policy |

## Security model

- Reading is always allowed. In stage E0 the tool **sends no writes and no control commands**.
- Writing (from E2) will require the `--allow-write` flag **and** a configured target with `AllowWrite: true`.
- Control (RUN/STOP/RESET, outputs, system operands) will additionally require `--allow-control` and `AllowControl: true`.
- Initialization (`init`) will require `--confirm-init <target-name>`.
- An ad hoc target (`--host`, `--serial`) **never** allows writing or control.
- Writes are not retried; only reads (idempotent) are retried.
- The policy (`SafetyPolicy`) exists and is tested, but in E0 it is not yet wired to any command because there are no write commands.

The tool stores no passwords or tokens. Do not put production addresses into repository files; use `appsettings.Local.json` (it is in `.gitignore`).

## Build and tests

Run the commands in the repository root (the single `.slnx` file is picked up automatically).

```powershell
dotnet build -c Release
dotnet test -c Release
dotnet publish src/Vlcom.Cli/Vlcom.Cli.csproj -c Release -o publish/vlcom-net48
```

.NET Framework has no single-file publishing, so the result is a folder. Copy the whole folder: `vlcom.exe` does not start without the libraries next to it. The end-to-end tests use a TCP server running inside the test process on `127.0.0.1`; they do not connect to any controller.

**Security updates:** Windows Update services .NET Framework, but not the .NET libraries shipped in the folder (`System.Text.Json`, `Microsoft.Extensions.*` and others). A fix in one of them needs a new version in `Directory.Packages.props` and a new package.

## Branches

| Branch | Purpose |
| :--- | :--- |
| `test` | Current work and test (beta) releases. Changes and pull requests go here. |
| `main` | Stable releases, after acceptance from `test`. |
| `compatibility/net48` | The same program for .NET Framework 4.8 (Windows 7 SP1 and 8.1). Changes come from `test` by merge, never the other way round. |
| `compatibility/net48-0.1.0-beta.1` | Sources of the .NET Framework 4.8 file in release `v0.1.0-beta.1`. Not developed further. |

## Structure

- `src/Vlcom.Core` - library: PCOM ASCII codec, transports (TCP, serial), operands, configuration, safety policy, result envelope.
- `src/Vlcom.Cli` - the `vlcom` executable.
- `tests/Vlcom.Tests` - unit and end-to-end tests.
- `compat` - the few .NET 10 features that neither .NET Framework 4.8 nor the `Polyfill` package has; `Directory.Build.targets` compiles them into every project.

## Known uncertainties (to be confirmed on hardware)

- The 16-bit word swap applies only to MF in the operand table; for ML/DW/SL/SDW it must be confirmed by measurement.
- The response checksum is computed without `/A` (the documentation computes the sum without the start-of-frame marker); the documentation gives no example response with a checksum value, so only the first read from a controller will confirm it.
- The format of the `/E...` error frame (the documentation does not describe it).
- The model table for the `id` command is incomplete; an unknown model yields raw data only.

## License

MIT, see the `LICENSE` file.
