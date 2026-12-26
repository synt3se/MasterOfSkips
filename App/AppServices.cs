using System.Text.Json;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace MasterOfSkips.App;

internal sealed record RegisteredStrategy(string Key, ISkipStrategy Strategy);

internal static class AppServices
{
    public static readonly JsonSerializerOptions Json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true
    };

    public static void Configure(IServiceCollection services, Command command)
    {
        services.AddLogging(log => log.SetMinimumLevel(LogLevel.Warning));
        services.AddSingleton(new RegisteredStrategy("rule-filter-v1", new RuleFilterStrategy()));
        if (command.IsLive) services.AddHostedService<StopOnKey>();
        if (command.Profile != "local") services.AddSingleton(new SemesterRepository(Required("SKIPS_DB")));
        if (command.IsRemote) AddHttpClients(services, new Uri(Required("SKIPS_HISTORY")));
        if (command.UsesQueue) AddNotifications(services, new Uri(Required("SKIPS_BROKER")));
    }

    public static Task CheckHistoryAsync(IServiceProvider services, Command command, CancellationToken token)
    {
        var clients = services.GetRequiredService<IHttpClientFactory>();
        var database = services.GetRequiredService<SemesterRepository>().DatabaseName;
        var expected = new HistoryMode(command.Profile, database, command.UsesQueue ? Queues.Lessons : null);
        return HttpHistory.CheckModeAsync(clients, expected, token);
    }

    private static string Required(string key) =>
        Environment.GetEnvironmentVariable(key) ?? throw new InvalidOperationException($"Укажите {key}.");

    private static void AddHttpClients(IServiceCollection services, Uri history)
    {
        services.AddHttpClient("History", client => client.BaseAddress = history);

        // В compose порты шести преподавателей следуют за портом истории.
        foreach (var subject in Curriculum.Subjects)
        {
            var teacher = new UriBuilder(history) { Port = history.Port + 1 + (int)subject };
            services.AddHttpClient(subject.ToString(), client => client.BaseAddress = teacher.Uri);
        }
    }

    private static void AddNotifications(IServiceCollection services, Uri broker)
    {
        var notifications = new LessonNotifications();
        services.AddSingleton(notifications);
        services.AddMassTransit(bus => bus.UsingRabbitMq((_, rabbit) =>
        {
            rabbit.Host(broker);
            rabbit.ReceiveEndpoint(Queues.Notifications, queue =>
                queue.Handler<AllLessonsRecorded>(context => notifications.ReceiveAsync(context.Message)));
        }));
        services.Configure<MassTransitHostOptions>(options =>
        {
            options.WaitUntilStarted = true;
            options.StartTimeout = TimeSpan.FromSeconds(30);
        });
    }
}
