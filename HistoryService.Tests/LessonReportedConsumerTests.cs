using MasterOfSkips.Messaging;
using static MasterOfSkips.HistoryService.LessonReportedConsumer;
using static Subject;

namespace HistoryService.Tests;

public class LessonReportedConsumerTests
{
    private static LessonReported Report(Subject subject) =>
        new LessonReported(7, 1, new LessonResult(subject, true, subject == Physics));

    [Test]
    public async Task OnlySixDistinctSubjectsConfirmTheDay()
    {
        var days = new InMemoryDayRepository();
        var history = new History(days);
        await history.StartDayAsync(1);
        foreach (var subject in Curriculum.Subjects.Take(5).Reverse())
            Assert.That(await RecordAsync(history, Report(subject)), Is.Null);

        // Дубль физики не заменяет английский, даже если пришло уже шесть сообщений.
        Assert.That(await RecordAsync(history, Report(Physics)), Is.Null);
        var last = Report(English);
        var expected = new AllLessonsRecorded(7, 1);
        Assert.That(await RecordAsync(history, last), Is.EqualTo(expected));
        Assert.That(await days.GetLastCompletedDayAsync(), Is.Null);

        // После сбоя между записью и отправкой уведомления брокер повторяет последнее сообщение.
        var restarted = new History(days);
        Assert.That(await RecordAsync(restarted, last), Is.EqualTo(expected));
        var lessons = Curriculum.Subjects.Select(s => Report(s).Lesson).ToArray();
        var result = await restarted.FinishDayAsync(new DayResult(1, lessons, 1, false));
        Assert.That(result.Lessons[(int)Physics].Asked, Is.True);
        Assert.That(result.Lessons[(int)English].Asked, Is.False);

        await restarted.StartDayAsync(2);
        Assert.That(await RecordAsync(restarted, last), Is.EqualTo(expected));
        Assert.That(await days.CountLessonsAsync(2), Is.Zero);
    }

    [Test]
    public async Task ConflictingDuplicateCannotReplaceTheFirstLesson()
    {
        var days = new InMemoryDayRepository();
        var history = new History(days);
        await history.StartDayAsync(1);
        var first = Report(Physics);
        await RecordAsync(history, first);
        var changedAnswer = first with { Lesson = new LessonResult(Physics, true, false) };
        var changedVisit = first with { Lesson = new LessonResult(Physics, false, true) };
        Assert.ThrowsAsync<InvalidOperationException>(() => RecordAsync(history, changedAnswer));
        Assert.ThrowsAsync<InvalidOperationException>(() => RecordAsync(history, changedVisit));
        Assert.That(await days.LoadLessonsAsync(1), Is.EqualTo(new[] { first.Lesson }));
    }
}
