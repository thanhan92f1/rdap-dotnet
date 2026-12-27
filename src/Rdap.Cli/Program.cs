namespace Rdap.Cli;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            // First Ctrl+C cancels the lookup; the process then exits with 130.
            e.Cancel = true;
            cancellation.Cancel();
        };

        Console.OutputEncoding = System.Text.Encoding.UTF8;
        return await CommandLine.RunAsync(args, Console.Out, Console.Error, handler: null, cancellation.Token)
            .ConfigureAwait(false);
    }
}
