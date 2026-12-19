namespace Vlcom.Core.Configuration;

/// <summary><c>vlcom</c> configuration (<c>appsettings.json</c> → <c>appsettings.Local.json</c> → <c>VLCOM__*</c> variables).</summary>
public sealed class VlcomOptions
{
    /// <summary>Named targets (controllers or simulators).</summary>
    public IList<TargetOptions> Targets { get; } = [];

    /// <summary>Audit log of write and control operations.</summary>
    public AuditOptions Audit { get; } = new();

    /// <summary>Integration with the <c>vlgen</c> tool.</summary>
    public VlgenOptions Vlgen { get; } = new();
}

/// <summary>Definition of a named target.</summary>
/// <remarks>
/// [WARNINGS AND CONSEQUENCES] <see cref="AllowWrite"/> and <see cref="AllowControl"/> are disabled by default. Site
/// configuration (addresses, write permissions) belongs in <c>appsettings.Local.json</c>, which must not be committed.
/// </remarks>
public sealed class TargetOptions
{
    /// <summary>Target name used in <c>--target</c>.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Transport kind: <c>tcp</c> or <c>serial</c>.</summary>
    public string Transport { get; set; } = "tcp";

    /// <summary>Host or IP address (<c>tcp</c> transport).</summary>
    public string? Host { get; set; }

    /// <summary>TCP port.</summary>
    public int Port { get; set; } = 20256;

    /// <summary>Serial port name, e.g. <c>COM3</c> (<c>serial</c> transport).</summary>
    public string? SerialPort { get; set; }

    /// <summary>Serial port baud rate.</summary>
    public int BaudRate { get; set; } = 57600;

    /// <summary>Serial port parity: <c>None</c>, <c>Even</c>, <c>Odd</c>, <c>Mark</c>, <c>Space</c>.</summary>
    public string Parity { get; set; } = "None";

    /// <summary>Controller Unit ID (0 = directly connected).</summary>
    public int UnitId { get; set; }

    /// <summary>Timeout of a single attempt in milliseconds.</summary>
    public int TimeoutMs { get; set; } = 2000;

    /// <summary>Number of read retries after a communication error.</summary>
    public int Retries { get; set; } = 2;

    /// <summary>Whether the target permits memory writes (also requires the <c>--allow-write</c> flag).</summary>
    public bool AllowWrite { get; set; }

    /// <summary>Whether the target permits control (also requires the <c>--allow-control</c> flag).</summary>
    public bool AllowControl { get; set; }
}

/// <summary>Audit log settings.</summary>
public sealed class AuditOptions
{
    /// <summary>Path of the JSONL audit log file.</summary>
    public string? LogPath { get; set; }
}

/// <summary>Settings for the <c>vlgen</c> integration.</summary>
public sealed class VlgenOptions
{
    /// <summary>Path to <c>vlgen.exe</c>.</summary>
    public string? ExePath { get; set; }
}
