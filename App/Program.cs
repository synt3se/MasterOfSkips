namespace MasterOfSkips.App;

internal static class Program
{
    public static async Task Main(string[] args)
    {
        try { await RunAsync(args); }
        catch (Exception error)
        {
            Console.Error.WriteLine($"Ошибка: {error.Message}");
            Environment.ExitCode = 1;
        }
    }

    internal static async Task RunAsync(string[] args, CancellationToken token = default)
    {
        var command = Command.Parse(args, Environment.GetEnvironmentVariable("SKIPS_PROFILE"));
        var builder = Host.CreateApplicationBuilder();
        AppServices.Configure(builder.Services, command);

        using var host = builder.Build();
        var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token, lifetime.ApplicationStopping);

        if (command.IsRemote) await AppServices.CheckHistoryAsync(host.Services, command, stop.Token);
        await host.StartAsync(stop.Token);
        try { await PlayAsync(command, host.Services, stop.Token); }
        catch (OperationCanceledException) when (lifetime.ApplicationStopping.IsCancellationRequested) { }
        finally { await host.StopAsync(); }
    }

    private static async Task PlayAsync(Command command, IServiceProvider services, CancellationToken token)
    {
        if (command.Name == "stats")
        {
            var registration = services.GetRequiredService<RegisteredStrategy>();
            await SemesterRunner.PrintStatsAsync(registration.Strategy, token);
            return;
        }

        var (semester, saveId) = await SemesterFactory.CreateAsync(command, services, token);
        if (command.IsLive)
            await SemesterRunner.RunTimedAsync(semester, token);
        else
            await SemesterRunner.RunAsync(semester, saveId, command.Days, token);
    }
}
