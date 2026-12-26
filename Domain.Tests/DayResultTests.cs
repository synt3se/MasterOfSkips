using static Subject;

namespace Domain.Tests;

public class DayResultTests
{
    private static readonly LessonResult[] Lessons = Curriculum.Subjects
        .Select(subject => new LessonResult(subject, true, subject == Physics)).ToArray();

    [Test]
    public void DayNeedsAPositiveNumberAndOneLessonForEachSubject()
    {
        Reject(0, Lessons);
        Reject(-1, Lessons);
        Reject(1, Lessons.Skip(1).ToArray());
        Reject(1, Lessons.Append(Lessons[0]).ToArray());
        Reject(1, null!);

        var invalid = Lessons.ToArray();
        invalid[0] = Lessons[1];
        Reject(1, invalid);
        invalid[0] = null!;
        Reject(1, invalid);
        invalid[0] = new LessonResult((Subject)99, true, false);
        Reject(1, invalid);
    }

    private static void Reject(int day, LessonResult[] lessons) =>
        Assert.Throws<InvalidDataException>(() => new DayResult(day, lessons, 1, false));

    [Test]
    public void MixedLessonsKeepTheQuestionOnPhysics()
    {
        var mixed = new[] { Lessons[4], Lessons[1], Lessons[5], Lessons[0], Lessons[3], Lessons[2] };

        Assert.That(new DayResult(1, mixed, 1, false).Lessons, Is.EqualTo(Lessons));
    }
}
