using System.Globalization;
using System.IO.Ports;
using Vlcom.Core.Reporting;
using Vlcom.Core.Transport;

namespace Vlcom.Core.Configuration;

/// <summary>Target transport kind.</summary>
public enum PcomTransportKind
{
    /// <summary>TCP (default port 20256).</summary>
    Tcp,

    /// <summary>Serial port.</summary>
    Serial,
}

/// <summary>Target selected for executing a command: from the configuration or given ad hoc.</summary>
/// <param name="Name">Target name (for an ad hoc target: <c>ad-hoc</c>).</param>
/// <param name="Transport">Transport kind.</param>
/// <param name="Host">Host or IP address (TCP).</param>
/// <param name="Port">TCP port.</param>
/// <param name="SerialPort">Serial port name.</param>
/// <param name="BaudRate">Serial port baud rate.</param>
/// <param name="SerialParity">Serial port parity.</param>
/// <param name="UnitId">Controller Unit ID.</param>
/// <param name="Timeout">Timeout of a single attempt.</param>
/// <param name="Retries">Number of read retries.</param>
/// <param name="AllowWrite">Whether the target permits writes (configured targets only).</param>
/// <param name="AllowControl">Whether the target permits control (configured targets only).</param>
/// <param name="IsAdHoc">Whether the target was given on the command line (<c>--host</c>, <c>--serial</c>).</param>
public sealed record ResolvedTarget(
    string Name,
    PcomTransportKind Transport,
    string? Host,
    int Port,
    string? SerialPort,
    int BaudRate,
    Parity SerialParity,
    int UnitId,
    TimeSpan Timeout,
    int Retries,
    bool AllowWrite,
    bool AllowControl,
    bool IsAdHoc)
{
    /// <summary>Timeout and retry settings for the transport.</summary>
    public PcomTransportOptions ToTransportOptions() => new(Timeout, Retries);

    /// <summary>Serial port settings (serial transport only).</summary>
    public PcomSerialSettings ToSerialSettings() =>
        new(SerialPort ?? throw new InvalidOperationException("Cel nie ma portu szeregowego."), BaudRate, SerialParity);
}

/// <summary>Target selection from command-line options.</summary>
/// <param name="TargetName">The <c>--target</c> value.</param>
/// <param name="Host">The <c>--host</c> value.</param>
/// <param name="Port">The <c>--port</c> value.</param>
/// <param name="SerialPort">The <c>--serial</c> value.</param>
/// <param name="BaudRate">The <c>--baud</c> value.</param>
/// <param name="UnitId">The <c>--unit</c> value.</param>
/// <param name="TimeoutMs">The <c>--timeout</c> value in milliseconds.</param>
public sealed record TargetSelection(
    string? TargetName = null,
    string? Host = null,
    int? Port = null,
    string? SerialPort = null,
    int? BaudRate = null,
    int? UnitId = null,
    int? TimeoutMs = null);

/// <summary>Resolves the target: <c>--target</c> (from the configuration) or ad hoc (<c>--host</c>, <c>--serial</c>).</summary>
public static class TargetResolver
{
    private const int DefaultPort = 20256;
    private const int DefaultBaudRate = 57600;
    private const int DefaultTimeoutMs = 2000;
    private const int DefaultRetries = 2;

    /// <summary>Selects the target.</summary>
    /// <param name="options">Configuration.</param>
    /// <param name="selection">Command-line options.</param>
    /// <exception cref="VlcomConfigurationException">No target, conflicting options, unknown target, or invalid value.</exception>
    public static ResolvedTarget Resolve(VlcomOptions options, TargetSelection selection)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(selection);

        int modes = (selection.TargetName is null ? 0 : 1) + (selection.Host is null ? 0 : 1) + (selection.SerialPort is null ? 0 : 1);
        if (modes == 0)
        {
            throw Usage("Podaj cel: --target <nazwa>, --host <adres> albo --serial <port>.");
        }

        if (modes > 1)
        {
            throw Usage("Opcje --target, --host i --serial wykluczają się wzajemnie.");
        }

        ValidateOverrides(selection);

        if (selection.TargetName is not null)
        {
            return ResolveNamed(options, selection);
        }

        return ResolveAdHoc(selection);
    }

    private static ResolvedTarget ResolveNamed(VlcomOptions options, TargetSelection selection)
    {
        if (selection.Port is not null || selection.BaudRate is not null)
        {
            throw Usage("Opcje --port i --baud nie łączą się z --target (adres i prędkość pochodzą z konfiguracji).");
        }

        string wanted = selection.TargetName!;
        TargetOptions? target = options.Targets.FirstOrDefault(
            candidate => string.Equals(candidate.Name, wanted, StringComparison.OrdinalIgnoreCase));
        if (target is null)
        {
            string known = options.Targets.Count == 0
                ? "brak celów w konfiguracji"
                : string.Join(", ", options.Targets.Select(candidate => candidate.Name));
            throw new VlcomConfigurationException(
                ToolIssueCodes.TargetUnknown,
                $"Nieznany cel '{wanted}'. Znane cele: {known}.");
        }

        bool isTcp = string.Equals(target.Transport, "tcp", StringComparison.OrdinalIgnoreCase);
        _ = Enum.TryParse(target.Parity, ignoreCase: true, out Parity parity);

        return new ResolvedTarget(
            target.Name,
            isTcp ? PcomTransportKind.Tcp : PcomTransportKind.Serial,
            target.Host,
            target.Port,
            target.SerialPort,
            target.BaudRate,
            parity,
            selection.UnitId ?? target.UnitId,
            TimeSpan.FromMilliseconds(selection.TimeoutMs ?? target.TimeoutMs),
            target.Retries,
            target.AllowWrite,
            target.AllowControl,
            IsAdHoc: false);
    }

    private static ResolvedTarget ResolveAdHoc(TargetSelection selection)
    {
        bool isTcp = selection.Host is not null;
        if (isTcp && selection.BaudRate is not null)
        {
            throw Usage("Opcja --baud dotyczy tylko --serial.");
        }

        if (!isTcp && selection.Port is not null)
        {
            throw Usage("Opcja --port dotyczy tylko --host.");
        }

        // [INTENT AND RATIONALE]
        // An ad hoc target never permits writes or control: permissions can come only from the configuration,
        // so that a typo in an address or script cannot enable writing to an unknown controller.
        return new ResolvedTarget(
            Name: "ad-hoc",
            Transport: isTcp ? PcomTransportKind.Tcp : PcomTransportKind.Serial,
            Host: selection.Host,
            Port: selection.Port ?? DefaultPort,
            SerialPort: selection.SerialPort,
            BaudRate: selection.BaudRate ?? DefaultBaudRate,
            SerialParity: Parity.None,
            UnitId: selection.UnitId ?? 0,
            Timeout: TimeSpan.FromMilliseconds(selection.TimeoutMs ?? DefaultTimeoutMs),
            Retries: DefaultRetries,
            AllowWrite: false,
            AllowControl: false,
            IsAdHoc: true);
    }

    private static void ValidateOverrides(TargetSelection selection)
    {
        CheckRange("--port", selection.Port, 1, 65535);
        CheckRange("--baud", selection.BaudRate, 1, 4_000_000);
        CheckRange("--unit", selection.UnitId, 0, 255);
        CheckRange("--timeout", selection.TimeoutMs, 1, 600_000);
    }

    private static void CheckRange(string option, int? value, int min, int max)
    {
        if (value is { } number && (number < min || number > max))
        {
            throw new VlcomConfigurationException(
                ToolIssueCodes.InvalidArgument,
                $"Opcja {option}: wartość {number.ToString(CultureInfo.InvariantCulture)} poza zakresem {min.ToString(CultureInfo.InvariantCulture)}-{max.ToString(CultureInfo.InvariantCulture)}.");
        }
    }

    private static VlcomConfigurationException Usage(string message) => new(ToolIssueCodes.Usage, message);
}
