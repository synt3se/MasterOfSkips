using static Domain.Tests.TestData;
using static Subject;

namespace Domain.Tests;

public class SavedHistoryTests
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task ExpulsionBecomesVisibleOnlyAfterHistoryConfirmsIt(bool saved)
    {
        var student = new TestStrategy { Plan = AttendExcept(Calculus) };
        var assignments = WithCoins((day, subject) => day == 2 && subject == Calculus);
        var history = new History(new InMemoryDayRepository());
        var writer = new ConfirmationHistory(history);
        var semester = new Semester(student, Teacher.CreateAll(assignments, history), writer, []);
        var first = await semester.PlayDayAsync();

        var playing = semester.PlayDayAsync();
        Assert.That(semester.LastDay, Is.SameAs(first));
        Assert.That(semester.Score, Is.EqualTo(2));
        Assert.That(semester.Expelled, Is.False);
        Assert.That(student.History.Attended(2, Physics), Is.False);

        if (saved)
        {
            writer.Confirmation.SetResult();
            var second = await playing.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(semester.LastDay, Is.SameAs(second));
            Assert.That(semester.Score, Is.Zero);
            Assert.That(semester.Expelled, Is.True);
            Assert.That(student.History.Attended(2, Physics), Is.True);
        }
        else
        {
            writer.Confirmation.SetException(new IOException());
            Assert.ThrowsAsync<IOException>(() => playing);
            Assert.That(semester.LastDay, Is.SameAs(first));
            Assert.That(semester.Score, Is.EqualTo(2));
            Assert.That(semester.NextDay, Is.EqualTo(2));
            Assert.That(student.History.Attended(2, Physics), Is.False);
        }
    }

    [Test]
    public void InconsistentDaysCannotBeLoaded()
    {
        var lessons = Curriculum.Subjects.Select(s => new LessonResult(s, s != Physics, s == Calculus)).ToArray();
        var first = new DayResult(1, lessons, 2, false);

        Reject(new DayResult(2, lessons, 2, false));
        Reject(first, first);
        Reject(first, null!);
        Reject(first, new DayResult(3, lessons, 4, false));
        var caught = lessons.Select(lesson => lesson with { Asked = true }).ToArray();
        Reject(new DayResult(1, caught, 0, true), new DayResult(2, lessons, 2, false));
    }

    private static void Reject(params DayResult[] days)
    {
        var history = new History(new InMemoryDayRepository());
        var teachers = Teacher.CreateAll(WithCoins((_, _) => false), history);
        Assert.Throws<InvalidDataException>(() => new Semester(new TestStrategy(), teachers, history, days));
    }

    private sealed class ConfirmationHistory(History history) : ISemesterHistory
    {
        public TaskCompletionSource Confirmation { get; } = new TaskCompletionSource();

        public Task StartDayAsync(int day) => history.StartDayAsync(day);

        public async Task<DayResult> FinishDayAsync(DayResult expected)
        {
            if (expected.Day == 2)
                await Confirmation.Task;
            return await history.FinishDayAsync(expected);
        }
    }
}
