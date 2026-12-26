using static Subject;

namespace Domain.Tests;

public class DayRecordingTests
{
    private InMemoryDayRepository _repository = null!;
    private History _history = null!;

    [SetUp]
    public void StartWithEmptyHistory()
    {
        _repository = new InMemoryDayRepository();
        _history = new History(_repository);
    }

    private static LessonResult[] AllPresent() =>
        Curriculum.Subjects.Select(subject => new LessonResult(subject, true, false)).ToArray();

    [Test]
    public async Task FourAnswersSurviveRestartOfTheSameDay()
    {
        var lessons = AllPresent();
        var expected = new DayResult(1, lessons, 1, false);
        await _history.StartDayAsync(1);
        foreach (var lesson in lessons.Take(4))
            await _history.ReportLessonResultAsync(1, lesson);

        Assert.That(await _history.AreAllLessonsRecordedAsync(1), Is.False);
        Assert.ThrowsAsync<InvalidDataException>(() => _history.FinishDayAsync(expected));
        Assert.That(_repository.LoadCompletedDays(), Is.Empty);

        // Пересоздаём сервис, оставляем тот же репозиторий с четырьмя записями.
        var resumed = new History(_repository);
        await resumed.StartDayAsync(1);
        Assert.That(await _repository.CountLessonsAsync(1), Is.EqualTo(4));
        foreach (var lesson in lessons.Reverse())
            await resumed.ReportLessonResultAsync(1, lesson);

        Assert.That(await _repository.CountLessonsAsync(1), Is.EqualTo(6));
        Assert.That(await resumed.AreAllLessonsRecordedAsync(1), Is.True);
        Assert.That(_repository.LoadCompletedDays(), Is.Empty);
        var result = await resumed.FinishDayAsync(expected);
        Assert.That(result.Lessons, Is.EqualTo(lessons));
    }

    [Test]
    public async Task RepeatedReportsMustMatchEvenAfterTomorrowStarts()
    {
        var physics = new LessonResult(Physics, true, false);
        var conflict = new LessonResult(Physics, true, true);
        await _history.StartDayAsync(1);
        await _history.ReportLessonResultAsync(1, physics);
        Assert.ThrowsAsync<InvalidOperationException>(() => _history.ReportLessonResultAsync(1, conflict));
        foreach (var lesson in AllPresent())
            await _history.ReportLessonResultAsync(1, lesson);

        // История хранит переданный счёт, даже если формула у студента изменилась.
        var first = await _history.FinishDayAsync(new DayResult(1, AllPresent(), 7, false));
        Assert.That(first.Score, Is.EqualTo(7));
        await _history.StartDayAsync(2);
        await _history.ReportLessonResultAsync(2, conflict);

        await _history.ReportLessonResultAsync(1, physics);
        Assert.ThrowsAsync<InvalidOperationException>(() => _history.ReportLessonResultAsync(1, conflict));
        Assert.That(await _history.FinishDayAsync(first), Is.SameAs(first));
        var changed = new DayResult(1, first.Lessons, 1, false);
        Assert.ThrowsAsync<InvalidOperationException>(() => _history.FinishDayAsync(changed));
        Assert.That(_repository.LoadCompletedDays(), Has.Count.EqualTo(1));
        Assert.That(await _repository.LoadLessonsAsync(2), Is.EqualTo(new[] { conflict }));
    }

    [Test]
    public async Task InvalidDayAndSubjectLeaveHistoryUnchanged()
    {
        var lesson = new LessonResult(Physics, true, false);
        Assert.ThrowsAsync<InvalidDataException>(() => _history.StartDayAsync(2));
        Assert.ThrowsAsync<InvalidOperationException>(() => _history.ReportLessonResultAsync(1, lesson));
        await _history.StartDayAsync(1);
        var invalid = new LessonResult((Subject)99, true, true);
        Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _history.ReportLessonResultAsync(1, invalid));
        Assert.ThrowsAsync<InvalidOperationException>(() => _history.ReportLessonResultAsync(2, lesson));
        Assert.That(await _repository.CountLessonsAsync(1), Is.Zero);
        Assert.That(_repository.LoadCompletedDays(), Is.Empty);
    }

    [Test]
    public async Task YesterdayChangesOnlyAfterTheDayIsComplete()
    {
        await _history.StartDayAsync(1);
        Assert.That(await _history.GetSubjectsAskedYesterdayAsync(1), Is.Empty);
        var lessons = AllPresent();
        lessons[(int)Physics] = new LessonResult(Physics, true, true);
        foreach (var lesson in lessons)
            await _history.ReportLessonResultAsync(1, lesson);

        Assert.ThrowsAsync<InvalidDataException>(() => _history.GetSubjectsAskedYesterdayAsync(2));
        await _history.FinishDayAsync(new DayResult(1, lessons, 1, false));
        Assert.That(await _history.GetSubjectsAskedYesterdayAsync(2), Is.EqualTo(new[] { Physics }));
        Assert.ThrowsAsync<InvalidDataException>(() => _history.GetSubjectsAskedYesterdayAsync(1));
    }
}
