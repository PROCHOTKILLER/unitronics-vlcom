using Microsoft.Extensions.Configuration;

namespace Vlcom.Cli.Commands;

/// <summary>Command execution context.</summary>
/// <param name="Command">Command name.</param>
/// <param name="Options">Command options and arguments.</param>
/// <param name="Global">Global options.</param>
/// <param name="Configuration">Composed configuration.</param>
/// <param name="Cancellation">Cancellation token (Ctrl+C).</param>
internal sealed record CommandContext(
    string Command,
    CliOptions Options,
    GlobalOptions Global,
    IConfiguration Configuration,
    CancellationToken Cancellation);
