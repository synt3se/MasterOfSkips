using MasterOfSkips.Storage;
using Npgsql;
using static Subject;

namespace Storage.Tests;

[Category("Postgres")]
public class PostgresDayRepositoryTests
{
    private readonly string _connection = Environment.GetEnvironmentVariable("SKIPS_TEST_DB") ?? "";
    private SemesterRepository _semesters = null!;
    private int _semesterId;
    private IDayRepository Days => _semesters.GetDayRepository(_semesterId);

    [OneTimeSetUp]
    public async Task Initialize()
    {
        if (string.IsNullOrWhiteSpace(_connection))
            Assert.Ignore("Для тестов PostgreSQL укажите отдельную базу в SKIPS_TEST_DB.");
        _semesters = new SemesterRepository(_connection);
        await _semesters.InitializeAsync();
    }

    [SetUp]
    public async Task CreateSemester()
    {
        var teachers = RandomAssignmentFactory.FromSeed(13).CreateAll();
        var semester = await _semesters.CreateAsync(13, "filter", teachers);
        _semesterId = semester.Id;
    }

    private static async Task<DayResult> RecordLessons(History history)
    {
        var lessons = Curriculum.Subjects.Select(s => new LessonResult(s, true, false)).ToArray();
        foreach (var lesson in lessons) await history.ReportLessonResultAsync(1, lesson);
        return new DayResult(1, lessons, 1, false);
    }

    [Test]
    public async Task ConcurrentDuplicateStartLessonAndFinishAreHarmless()
    {
        var first = new History(Days);
        var second = new History(Days);
        await Task.WhenAll(first.StartDayAsync(1), second.StartDayAsync(1));
        var physics = new LessonResult(Physics, true, false);
        await Task.WhenAll(first.ReportLessonResultAsync(1, physics), second.ReportLessonResultAsync(1, physics));
        Assert.That(await Days.CountLessonsAsync(1), Is.EqualTo(1));
        var day = await RecordLessons(first);

        var results = await Task.WhenAll(first.FinishDayAsync(day), second.FinishDayAsync(day));
        Assert.That(results[0].Matches(results[1]), Is.True);
        Assert.That((await _semesters.LoadAsync(_semesterId)).Days, Has.Count.EqualTo(1));

        await first.StartDayAsync(2);
        await second.ReportLessonResultAsync(1, physics);
        var conflict = new LessonResult(Physics, true, true);
        Assert.ThrowsAsync<InvalidOperationException>(() => second.ReportLessonResultAsync(1, conflict));
        Assert.That(await Days.CountLessonsAsync(2), Is.Zero);
    }

    [Test]
    public async Task OnlyOneOfTwoConflictingOutcomesCanWin()
    {
        var first = new History(Days);
        var second = new History(Days);
        await first.StartDayAsync(1);
        var day = await RecordLessons(first);

        var onePoint = first.FinishDayAsync(day);
        var twoPoints = second.FinishDayAsync(new DayResult(1, day.Lessons, 2, false));
        Assert.ThrowsAsync<InvalidOperationException>(() => Task.WhenAll(onePoint, twoPoints));
        Assert.That(onePoint.IsCompletedSuccessfully, Is.Not.EqualTo(twoPoints.IsCompletedSuccessfully));

        var winner = onePoint.IsCompletedSuccessfully ? await onePoint : await twoPoints;
        var saved = await _semesters.GetDayRepository(_semesterId).FindDayAsync(1);
        Assert.That(winner.Matches(saved), Is.True);
    }

    [TestCase("Score")]
    [TestCase("Expelled")]
    public async Task DatabaseRejectsHalfAnOutcome(string column)
    {
        await new History(Days).StartDayAsync(1);
        await using var db = NpgsqlDataSource.Create(_connection);
        string sql = column == "Score"
            ? @"UPDATE ""Days"" SET ""Score"" = 1 WHERE ""SemesterId"" = @id AND ""Day"" = 1"
            : @"UPDATE ""Days"" SET ""Expelled"" = false WHERE ""SemesterId"" = @id AND ""Day"" = 1";
        await using var update = db.CreateCommand(sql);
        update.Parameters.AddWithValue("id", _semesterId);
        var error = Assert.ThrowsAsync<PostgresException>(() => update.ExecuteNonQueryAsync());
        Assert.That(error!.ConstraintName, Is.EqualTo("CK_Days_Outcome"));
        Assert.That(await Days.GetLastCompletedDayAsync(), Is.Null);
    }

    [Test]
    public async Task ZeroScoreIsACompletedDayAfterExpulsion()
    {
        var history = new History(Days);
        await history.StartDayAsync(1);
        var lessons = Curriculum.Subjects.Select(s => new LessonResult(s, s != Physics, s == Physics)).ToArray();
        foreach (var lesson in lessons) await history.ReportLessonResultAsync(1, lesson);

        await history.FinishDayAsync(new DayResult(1, lessons, 0, true));
        var day = (await _semesters.LoadAsync(_semesterId)).Days.Single();
        Assert.That(day.Score, Is.Zero);
        Assert.That(day.Expelled, Is.True);
        Assert.ThrowsAsync<InvalidDataException>(() => new History(Days).StartDayAsync(2));
    }
}
