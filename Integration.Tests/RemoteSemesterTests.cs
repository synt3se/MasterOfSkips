using System.Net;
using System.Net.Http.Json;
using MasterOfSkips.App;
using MasterOfSkips.Messaging;
using MasterOfSkips.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MasterOfSkips.Integration.Tests;

// Только одно приложение должно читать очередь уведомлений.
[NonParallelizable]
public class RemoteSemesterTests
{
    private const string StrategyKey = "rule-filter-v1";
    private SemesterRepository _store = null!;
    private HttpClient _client = null!;
    private Command _command = null!;
    private CancellationTokenSource _timeout = null!;

    [OneTimeSetUp]
    public async Task Connect()
    {
        string? db = Environment.GetEnvironmentVariable("SKIPS_TEST_DB");
        string? url = Environment.GetEnvironmentVariable("SKIPS_TEST_HISTORY");
        if (string.IsNullOrWhiteSpace(db) || string.IsNullOrWhiteSpace(url))
            Assert.Ignore("Нужны SKIPS_TEST_DB и SKIPS_TEST_HISTORY. См. инструкцию запуска.");
        if (db != Environment.GetEnvironmentVariable("SKIPS_DB") || url != Environment.GetEnvironmentVariable("SKIPS_HISTORY"))
            Assert.Fail("Приложение должно использовать тестовые БД и сервер истории.");

        _command = Command.Parse(["new", "13"], Environment.GetEnvironmentVariable("SKIPS_PROFILE"));
        if (!_command.IsRemote) Assert.Fail("Укажите профиль network или queue.");
        if (_command.UsesQueue && (string.IsNullOrWhiteSpace(Queues.Lessons) || Queues.Lessons == "skips-lessons"))
            Assert.Fail("Для тестов задайте отдельную очередь SKIPS_QUEUE.");
        _store = new SemesterRepository(db);
        _client = new HttpClient { BaseAddress = new Uri(url) };
        var mode = await _client.GetFromJsonAsync<HistoryMode>("mode");
        Assert.That(mode, Is.EqualTo(new HistoryMode(_command.Profile, _store.DatabaseName,
            _command.UsesQueue ? Queues.Lessons : null)));
        await _store.InitializeAsync();
    }

    [OneTimeTearDown]
    public void DisposeClient() => _client?.Dispose();

    [SetUp]
    public void SetTimeout() => _timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));

    [TearDown]
    public void DisposeTimeout() => _timeout.Dispose();

    private Task<SavedSemester> CreateAsync(int seed) =>
        _store.CreateAsync(seed, StrategyKey, RandomAssignmentFactory.FromSeed(seed).CreateAll());

    [Test]
    public void HistoryMustUseTheSameProfileDatabaseAndQueue()
    {
        var services = new ServiceCollection();
        AppServices.Configure(services, _command);
        using var provider = services.BuildServiceProvider();
        var clients = provider.GetRequiredService<IHttpClientFactory>();
        var expected = new HistoryMode(_command.Profile, _store.DatabaseName, _command.UsesQueue ? Queues.Lessons : null);
        Assert.ThrowsAsync<InvalidOperationException>(() =>
            HttpHistory.CheckModeAsync(clients, expected with { Profile = "other" }, _timeout.Token));
        Assert.ThrowsAsync<InvalidOperationException>(() =>
            HttpHistory.CheckModeAsync(clients, expected with { Database = "other" }, _timeout.Token));
        Assert.ThrowsAsync<InvalidOperationException>(() =>
            HttpHistory.CheckModeAsync(clients, expected with { Queue = "other" }, _timeout.Token));
    }

    [Test]
    public async Task PublicEndpointsHideAssignmentsAndRejectIncompleteDays()
    {
        var save = await CreateAsync(13);
        string semester = $"semesters/{save.Id}";
        string day = $"{semester}/days/1";
        using var created = await _client.PostAsJsonAsync("semesters", new { seed = 13, strategy = StrategyKey });
        using var loaded = await _client.GetAsync(semester);
        using var hidden = await _client.GetAsync($"internal/{day}/Physics");
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(loaded.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(hidden.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

        using var invalid = await _client.PostAsync("semesters/0/days/1", null);
        Assert.That(invalid.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        using var started = await _client.PostAsync(day, null);
        started.EnsureSuccessStatusCode();
        var first = await SemesterFactory.CreateLocal(13, new RuleFilterStrategy()).PlayDayAsync();
        using var missing = await _client.PutAsJsonAsync(day, new { first.Day, first.Lessons, first.Score });
        using var wrongDay = await _client.PutAsJsonAsync(day, new DayResult(2, first.Lessons, 1, false));
        using var incomplete = await _client.PutAsJsonAsync(day, first);
        Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(wrongDay.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(incomplete.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That((await _store.LoadAsync(save.Id)).Days, Is.Empty);
    }

    private async Task RecordLessonsWithoutOutcomeAsync(int id, DayResult first)
    {
        var builder = Host.CreateApplicationBuilder();
        AppServices.Configure(builder.Services, _command);
        using var host = builder.Build();
        await host.StartAsync(_timeout.Token);
        try
        {
            var clients = host.Services.GetRequiredService<IHttpClientFactory>();
            var notifications = host.Services.GetService<LessonNotifications>();
            Assert.That(notifications != null, Is.EqualTo(_command.UsesQueue));
            var history = new HttpHistory(clients, id, notifications, _timeout.Token);
            var teachers = HttpTeacher.CreateAll(clients, id, _timeout.Token);
            await history.StartDayAsync(1);
            foreach (var teacher in teachers)
                await teacher.ConductLessonAsync(1, first.Lessons[(int)teacher.Subject].Attended);

            // Все уроки записаны, но студент закрыл приложение до отправки счёта.
            if (notifications != null)
                await notifications.WaitAsync(id, 1, _timeout.Token);
            var error = Assert.ThrowsAsync<HttpRequestException>(() => teachers[0].ConductLessonAsync(2, false));
            Assert.That(error!.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        }
        finally
        {
            await host.StopAsync();
        }
    }

    [Test]
    public async Task ResumeReplaysAnOpenDayAfterThePreviousStudentReadTheNotification()
    {
        var save = await CreateAsync(13);
        var local = SemesterFactory.CreateLocal(13, new RuleFilterStrategy());
        var first = await local.PlayDayAsync();
        await RecordLessonsWithoutOutcomeAsync(save.Id, first);
        string day = $"semesters/{save.Id}/days/1";
        var changedLessons = first.Lessons.ToArray();
        changedLessons[0] = changedLessons[0] with { Attended = false };
        using var conflict = await _client.PutAsJsonAsync(day, new DayResult(1, changedLessons, first.Score, first.Expelled));
        Assert.That(conflict.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That((await _store.LoadAsync(save.Id)).Days, Is.Empty);

        await App.Program.RunAsync(["resume", save.Id.ToString(), "1"], _timeout.Token);
        var restored = await _store.LoadAsync(save.Id);
        Assert.That(restored.Days.Single().Matches(first), Is.True);

        using var repeated = await _client.PutAsJsonAsync(day, first);
        repeated.EnsureSuccessStatusCode();
        using var changed = await _client.PutAsJsonAsync(day, new DayResult(1, first.Lessons, first.Score + 1, first.Expelled));
        Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        var answer = await _client.GetFromJsonAsync<TeacherAnswer>($"{day}/Physics");
        Assert.That(answer!.Asked, Is.EqualTo(first.Lessons[(int)Subject.Physics].Asked));
    }

    [TestCase(13, 37, 1, 38, 170)]
    [TestCase(13, 0, 100, 100, 476)]
    [TestCase(1, 0, 100, 7, 0)]
    public async Task RemoteResumeMatchesLocalGame(int seed, int localDays, int requested, int finalDay, int score)
    {
        var save = await CreateAsync(seed);
        if (localDays > 0)
        {
            var history = new History(_store.GetDayRepository(save.Id));
            var teachers = Teacher.CreateAll(save.Assignments, history);
            var local = new Semester(new RuleFilterStrategy(), teachers, history, []);
            await SemesterRunner.PlayDaysAsync(local, localDays);
        }

        await App.Program.RunAsync(["resume", save.Id.ToString(), requested.ToString()], _timeout.Token);

        var restored = await _store.LoadAsync(save.Id);
        Assert.That(restored.Days, Has.Count.EqualTo(finalDay));
        var reference = SemesterFactory.CreateLocal(seed, new RuleFilterStrategy());
        foreach (var day in restored.Days)
            Assert.That(day.Matches(await reference.PlayDayAsync()), Is.True, $"День {day.Day}");
        Assert.That(restored.Days.Last().Score, Is.EqualTo(score));
    }
}
