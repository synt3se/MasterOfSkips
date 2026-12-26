using MasterOfSkips.Storage;
using Npgsql;
using static Subject;

namespace Storage.Tests;

[Category("Postgres")]
public class SemesterRepositoryTests
{
    private const int Seed = 2;
    private readonly string _connection = Environment.GetEnvironmentVariable("SKIPS_TEST_DB") ?? "";

    [OneTimeSetUp]
    public async Task InitializeDatabase()
    {
        if (string.IsNullOrWhiteSpace(_connection))
            Assert.Ignore("Для тестов PostgreSQL укажите отдельную базу в SKIPS_TEST_DB.");
        await Open().InitializeAsync();
    }

    private SemesterRepository Open() => new SemesterRepository(_connection);

    // Задаём правила вручную, чтобы заметить повторную генерацию по seed при загрузке.
    private static TeacherAssignment[] Assignments() => new[]
    {
        new TeacherAssignment(Calculus, new CoinRule(new SeededCoin(Seed, Calculus))),
        new TeacherAssignment(LinearAlgebra, new CopyRule(LinearAlgebra)),
        new TeacherAssignment(DiscreteMath, new XorRule(Programming, Calculus)),
        new TeacherAssignment(Programming, new CopyRule(Calculus)),
        new TeacherAssignment(Physics, new CopyRule(Programming)),
        new TeacherAssignment(English, new CopyRule(Physics))
    };

    [Test]
    public async Task BeforeFirstDayReloadKeepsAllAssignmentsAndStrategy()
    {
        var expected = Assignments();
        var created = await Open().CreateAsync(Seed, "filter", expected.Reverse().ToArray());
        var saved = await Open().LoadAsync(created.Id);

        Assert.That(saved.Id, Is.EqualTo(created.Id));
        Assert.That(saved.Seed, Is.EqualTo(Seed));
        Assert.That(saved.Strategy, Is.EqualTo("filter"));
        Assert.That(saved.Days, Is.Empty);
        Assert.That(saved.Assignments, Is.EqualTo(expected).UsingPropertiesComparer());
    }

    [TestCase(6)]
    [TestCase(37)]
    public async Task ResumedGameMatchesEveryDayOfUninterruptedGame(int completedDays)
    {
        var created = await Open().CreateAsync(Seed, "filter", Assignments());
        var memory = new InMemoryDayRepository();
        var reference = OpenGame(created, memory);
        var days = Open().GetDayRepository(created.Id);
        var game = OpenGame(created, days);
        await PlayUntil(game, reference, completedDays);

        // Приложение остановилось после четырёх занятий следующего дня.
        var expectedDays = memory.LoadCompletedDays();
        var nextDay = await reference.PlayDayAsync();
        var partial = new History(days);
        await partial.StartDayAsync(nextDay.Day);
        foreach (var lesson in nextDay.Lessons.Take(4))
            await partial.ReportLessonResultAsync(nextDay.Day, lesson);
        Assert.ThrowsAsync<InvalidDataException>(() => partial.FinishDayAsync(nextDay));

        var store = Open();
        var saved = await store.LoadAsync(created.Id);
        var resumedDays = store.GetDayRepository(saved.Id);
        Assert.That(saved.Days, Is.EqualTo(expectedDays).UsingPropertiesComparer());
        Assert.That(saved.Assignments, Is.EqualTo(Assignments()).UsingPropertiesComparer());
        Assert.That(await resumedDays.FindDayAsync(nextDay.Day), Is.Null);
        Assert.That(await resumedDays.CountLessonsAsync(nextDay.Day), Is.EqualTo(4));

        var resumed = OpenGame(saved, resumedDays);
        Assert.That(resumed.NextDay, Is.EqualTo(completedDays + 1));
        Assert.That(resumed.Score, Is.EqualTo(expectedDays.Last().Score));
        Assert.That(await resumed.PlayDayAsync(), Is.EqualTo(nextDay).UsingPropertiesComparer());
        await PlayUntil(resumed, reference, Curriculum.SemesterLengthDays);

        var finished = await Open().LoadAsync(saved.Id);
        Assert.That(finished.Days, Is.EqualTo(memory.LoadCompletedDays()).UsingPropertiesComparer());
        Assert.ThrowsAsync<InvalidDataException>(() => resumed.PlayDayAsync());
    }

    private static Semester OpenGame(SavedSemester saved, IDayRepository days)
    {
        var history = new History(days);
        var teachers = Teacher.CreateAll(saved.Assignments, history);
        return new Semester(new RuleFilterStrategy(), teachers, history, saved.Days);
    }

    private static async Task PlayUntil(Semester game, Semester reference, int lastDay)
    {
        for (int day = game.NextDay; day <= lastDay; day++)
        {
            var expected = await reference.PlayDayAsync();
            Assert.That(await game.PlayDayAsync(), Is.EqualTo(expected).UsingPropertiesComparer(), $"День {day}");
        }
    }

    [Test]
    public async Task SameSeedDoesNotMixSemestersOrRegenerateRules()
    {
        var store = Open();
        var first = await store.CreateAsync(Seed, "filter", Assignments());
        var other = Assignments();
        other[0] = new TeacherAssignment(Calculus, new CopyRule(English));
        var second = await store.CreateAsync(Seed, "filter", other);

        await OpenGame(first, store.GetDayRepository(first.Id)).PlayDayAsync();
        Assert.That(await store.GetDayRepository(second.Id).FindDayAsync(1), Is.Null);
        Assert.That((await store.LoadRuleAsync(first.Id, Calculus)).Kind, Is.EqualTo(RuleKind.Coin));
        Assert.That((await store.LoadRuleAsync(second.Id, Calculus)).Kind, Is.EqualTo(RuleKind.Copy));
    }

    [Test]
    public void CoinFromAnotherSemesterCannotBeSavedWithThisSeed()
    {
        var assignments = Assignments();
        assignments[0] = new TeacherAssignment(Calculus, new CoinRule(new SeededCoin(Seed + 1, Calculus)));
        Assert.ThrowsAsync<InvalidDataException>(() => Open().CreateAsync(Seed, "filter", assignments));
    }

    [Test]
    public async Task MissingOrDamagedAssignmentIsRejected()
    {
        var store = Open();
        var incomplete = Assignments().Skip(1).ToArray();
        Assert.ThrowsAsync<InvalidDataException>(() => store.CreateAsync(Seed, "filter", incomplete));
        var saved = await store.CreateAsync(Seed, "filter", Assignments());

        // Удаляем второй аргумент XOR только у преподавателя из этого теста.
        await using var db = NpgsqlDataSource.Create(_connection);
        await using var command = db.CreateCommand("""
            UPDATE "Teachers" SET "Second" = NULL
            WHERE "SemesterId" = @id AND "Second" IS NOT NULL
            """);
        command.Parameters.AddWithValue("id", saved.Id);
        Assert.That(await command.ExecuteNonQueryAsync(), Is.EqualTo(1));
        Assert.ThrowsAsync<InvalidDataException>(() => store.LoadAsync(saved.Id));
        Assert.ThrowsAsync<InvalidDataException>(() => store.LoadRuleAsync(saved.Id, DiscreteMath));
    }
}
