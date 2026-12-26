using static Subject;
using static Domain.Tests.TestData;

namespace Domain.Tests;

public class HistoryTests
{
    [Test]
    public async Task OnlyTeachersSeeQuestionsAtSkippedLessons()
    {
        var student = new TestStrategy { Plan = AttendExcept(Programming, Physics) };
        var assignments = WithCoins((day, subject) => subject == Calculus || subject == Programming);
        var semester = CreateSemester(student, assignments);

        var result = await semester.PlayDayAsync();

        var history = student.History;
        Assert.That(history, Is.Not.InstanceOf<ITeacherHistory>());
        Assert.That(history, Is.Not.InstanceOf<ISemesterHistory>());
        Assert.That(history, Is.Not.InstanceOf<ILessonReporter>());
        Assert.That(history.WasAsked(1, Calculus), Is.True);
        Assert.That(history.WasAsked(1, LinearAlgebra), Is.False);
        Assert.That(history.WasAsked(1, Programming), Is.Null);
        Assert.That(history.WasAsked(1, Physics), Is.Null);
        Assert.That(result.Lessons[(int)Programming].Asked, Is.True);
        Assert.That(result.Lessons[(int)Physics].Asked, Is.False);
        Assert.That(history.Attended(0, Physics), Is.False);
        Assert.That(history.WasAsked(2, Physics), Is.Null);
        Assert.Throws<ArgumentOutOfRangeException>(() => history.WasAsked(1, (Subject)99));
    }

    [Test]
    public async Task StoredDaysAndLessonsCannotBeEdited()
    {
        var semester = CreateSemester(new TestStrategy(), WithCoins((day, subject) => false));
        var day = await semester.PlayDayAsync();
        var lessons = day.Lessons.ToList();
        var copy = new DayResult(1, lessons, 1, false);
        lessons.Clear();

        Assert.That(copy.Lessons, Is.EqualTo(day.Lessons));
        AssertReadOnly(day.Lessons);
        AssertReadOnly(Curriculum.Subjects);
    }

    private static void AssertReadOnly<T>(IReadOnlyList<T> items)
    {
        var list = items as IList<T>;
        if (list == null) return;
        Assert.Throws<NotSupportedException>(() => list[0] = items[0]);
        Assert.Throws<NotSupportedException>(() => list.Clear());
    }
}
