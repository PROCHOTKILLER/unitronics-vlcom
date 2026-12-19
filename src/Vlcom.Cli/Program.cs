using Vlcom.Cli.Commands;

// [INTENT AND RATIONALE] Ctrl+C cancels the current request instead of killing the process mid-frame.
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

return await CommandApp.RunAsync(args, cancellation.Token).ConfigureAwait(false);
