namespace MasterOfSkips.App;

internal sealed class StopOnKey(IHostApplicationLifetime lifetime) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (Console.IsInputRedirected) return;

        while (!Console.KeyAvailable)
            await Task.Delay(TimeSpan.FromMilliseconds(100), stoppingToken);

        Console.ReadKey(intercept: true);
        lifetime.StopApplication();
    }
}
