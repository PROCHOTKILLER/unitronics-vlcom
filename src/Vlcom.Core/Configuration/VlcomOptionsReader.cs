using System.Globalization;
using System.IO.Ports;
using Microsoft.Extensions.Configuration;
using Vlcom.Core.Reporting;

namespace Vlcom.Core.Configuration;

/// <summary>Reads and validates <see cref="VlcomOptions"/> from <see cref="IConfiguration"/>.</summary>
/// <remarks>
/// [ARCHITECTURE AND ADR] Reading is manual (no reflection-based binder): every error has a readable message with the key name,
/// and behavior does not depend on the binder library version. The <c>VLCOM__Targets__0__Host</c> environment variables end up in the
/// configuration as the <c>Targets:0:Host</c> key (the <c>VLCOM__</c> prefix is stripped when the provider is registered).
/// </remarks>
public static class VlcomOptionsReader
{
    /// <summary>Loads the options; throws <see cref="VlcomConfigurationException"/> on an invalid value.</summary>
    /// <param name="configuration">Composed configuration.</param>
    public static VlcomOptions Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var options = new VlcomOptions();
        options.Audit.LogPath = NullIfEmpty(configuration["Audit:LogPath"]);
        options.Vlgen.ExePath = NullIfEmpty(configuration["Vlgen:ExePath"]);

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (IConfigurationSection section in configuration.GetSection("Targets").GetChildren())
        {
            TargetOptions target = ReadTarget(section);
            if (!names.Add(target.Name))
            {
                throw Invalid($"Targets:{section.Key}:Name", $"Nazwa celu '{target.Name}' występuje więcej niż raz.");
            }

            options.Targets.Add(target);
        }

        return options;
    }

    private static TargetOptions ReadTarget(IConfigurationSection section)
    {
        string prefix = $"Targets:{section.Key}";
        string name = NullIfEmpty(section["Name"]) ?? throw Invalid($"{prefix}:Name", "Brak nazwy celu.");

        string transport = NullIfEmpty(section["Transport"]) ?? "tcp";
        if (!string.Equals(transport, "tcp", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(transport, "serial", StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid($"{prefix}:Transport", $"Nieznany transport '{transport}'. Dozwolone: tcp, serial.");
        }

        bool isTcp = string.Equals(transport, "tcp", StringComparison.OrdinalIgnoreCase);
        string? host = NullIfEmpty(section["Host"]);
        string? serialPort = NullIfEmpty(section["SerialPort"]);
        if (isTcp && host is null)
        {
            throw Invalid($"{prefix}:Host", $"Cel '{name}' (tcp) wymaga pola Host.");
        }

        if (!isTcp && serialPort is null)
        {
            throw Invalid($"{prefix}:SerialPort", $"Cel '{name}' (serial) wymaga pola SerialPort.");
        }

        string parity = NullIfEmpty(section["Parity"]) ?? "None";
        if (!Enum.TryParse(parity, ignoreCase: true, out Parity _))
        {
            throw Invalid($"{prefix}:Parity", $"Nieznana parzystość '{parity}'. Dozwolone: None, Even, Odd, Mark, Space.");
        }

        return new TargetOptions
        {
            Name = name,
            Transport = isTcp ? "tcp" : "serial",
            Host = host,
            Port = ReadInt(section, "Port", 20256, 1, 65535, prefix),
            SerialPort = serialPort,
            BaudRate = ReadInt(section, "BaudRate", 57600, 1, 4_000_000, prefix),
            Parity = parity,
            UnitId = ReadInt(section, "UnitId", 0, 0, 255, prefix),
            TimeoutMs = ReadInt(section, "TimeoutMs", 2000, 1, 600_000, prefix),
            Retries = ReadInt(section, "Retries", 2, 0, 10, prefix),
            AllowWrite = ReadBool(section, "AllowWrite", prefix),
            AllowControl = ReadBool(section, "AllowControl", prefix),
        };
    }

    private static int ReadInt(IConfigurationSection section, string key, int defaultValue, int min, int max, string prefix)
    {
        string? text = NullIfEmpty(section[key]);
        if (text is null)
        {
            return defaultValue;
        }

        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value < min || value > max)
        {
            throw Invalid(
                $"{prefix}:{key}",
                $"Wartość '{text}' musi być liczbą całkowitą z zakresu {min.ToString(CultureInfo.InvariantCulture)}-{max.ToString(CultureInfo.InvariantCulture)}.");
        }

        return value;
    }

    private static bool ReadBool(IConfigurationSection section, string key, string prefix)
    {
        string? text = NullIfEmpty(section[key]);
        if (text is null)
        {
            return false;
        }

        return bool.TryParse(text, out bool value)
            ? value
            : throw Invalid($"{prefix}:{key}", $"Wartość '{text}' musi być true albo false.");
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static VlcomConfigurationException Invalid(string key, string message) =>
        new(ToolIssueCodes.ConfigInvalid, $"Konfiguracja, klucz '{key}': {message}");
}
