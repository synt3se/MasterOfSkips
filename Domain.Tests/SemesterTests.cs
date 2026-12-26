using static Subject;
using static Domain.Tests.TestData;

namespace Domain.Tests;

public class SemesterTests
{
    [TestCase(true, true, false, 1, TestName = "Пришёл и спросили - один балл за пирожок")]
    [TestCase(true, false, false, 1, TestName = "Пришёл и не спросили - один балл за пирожок")]
    [TestCase(false, true, true, 0, TestName = "Прогулял и спросили - отчисление")]
    [TestCase(false, false, false, 2, TestName = "Прогулял и не спросили - балл за прогул и балл за пирожок")]
    public async Task CalculusAttendanceAndQuestionDetermineTheOutcome(
        bool present, bool asked, bool expectedExpulsion, int expectedScore)
    {
        var strategy = new TestStrategy();
        strategy.Plan[(int)Calculus] = present;
        var assignments = WithCoins((day, subject) => subject == Calculus && asked);
        var semester = CreateSemester(strategy, assignments);

        var day = await semester.PlayDayAsync();

        Assert.That(day.Lessons[(int)Calculus], Is.EqualTo(new LessonResult(Calculus, present, asked)));
        Assert.That(day.Expelled, Is.EqualTo(expectedExpulsion));
        Assert.That(day.Score, Is.EqualTo(expectedScore));
        Assert.That(semester.Score, Is.EqualTo(day.Score));
        Assert.That(semester.Expelled, Is.EqualTo(day.Expelled));
        Assert.That(strategy.History.Attended(1, Calculus), Is.EqualTo(present));
    }

    [TestCase(false, 0)]
    [TestCase(true, 8)]
    public async Task FourDaysFromTheExample(bool attendEnglish, int finalScore)
    {
        TeacherAssignment[] assignments =
        {
            new TeacherAssignment(Calculus, new CoinRule(new TestCoin(day => day != 3))),
            new TeacherAssignment(LinearAlgebra, new CopyRule(Calculus)),
            new TeacherAssignment(DiscreteMath, new XorRule(Calculus, LinearAlgebra)),
            new TeacherAssignment(Programming, new CopyRule(DiscreteMath)),
            new TeacherAssignment(Physics, new CopyRule(Physics)),
            new TeacherAssignment(English, new XorRule(English, Programming))
        };
        var student = new TestStrategy();
        var repository = new InMemoryDayRepository();
        var semester = CreateSemester(student, assignments, repository);
        await semester.PlayDayAsync();
        student.Plan = AttendExcept(Physics, English);
        await semester.PlayDayAsync();

        student = new TestStrategy { Plan = AttendExcept(Calculus, DiscreteMath) };
        semester = CreateSemester(student, assignments, repository);
        Assert.That(student.Calls, Is.Zero);
        Assert.That(semester.Score, Is.EqualTo(4));
        await semester.PlayDayAsync();
        Assert.That(student.History.WasAsked(2, Calculus), Is.True);
        Assert.That(student.History.WasAsked(2, Programming), Is.False);
        Assert.That(student.History.WasAsked(2, Physics), Is.Null);
        student.Plan = attendEnglish ? AttendExcept() : AttendExcept(English);
        await semester.PlayDayAsync();

        var days = repository.LoadCompletedDays();
        Assert.That(days.Select(day => day.Score), Is.EqualTo(new[] { 1, 4, 7, finalScore }));
        Assert.That(QuestionsOn(days[0]), Is.EqualTo(new[] { Calculus }));
        Assert.That(QuestionsOn(days[1]), Is.EqualTo(new[] { Calculus, LinearAlgebra, DiscreteMath }));
        Assert.That(QuestionsOn(days[2]), Is.EqualTo(new[] { LinearAlgebra, Programming }));
        Assert.That(QuestionsOn(days[3]), Is.EqualTo(new[] { Calculus, DiscreteMath, English }));
        Assert.That(semester.Expelled, Is.EqualTo(!attendEnglish));
    }

    [Test]
    public async Task ExpulsionErasesEarlierPleasureAndStopsBeforePlanningOrTossingAgain()
    {
        var strategy = new TestStrategy { Plan = AttendExcept(Calculus) };
        var calls = new List<Subject>();
        var assignments = WithCoins((day, subject) => day == 3 && subject == Calculus, calls);
        var repository = new InMemoryDayRepository();
        var semester = CreateSemester(strategy, assignments, repository);

        Assert.That((await semester.PlayDayAsync()).Score, Is.EqualTo(2));
        Assert.That((await semester.PlayDayAsync()).Score, Is.EqualTo(4));
        Assert.That((await semester.PlayDayAsync()).Expelled, Is.True);
        Assert.That(semester.Score, Is.Zero);

        Assert.That(repository.LoadCompletedDays()[1].Score, Is.EqualTo(4));
        Assert.ThrowsAsync<InvalidOperationException>(() => semester.PlayDayAsync());
        Assert.That(repository.LoadCompletedDays(), Has.Count.EqualTo(3));

        var restored = CreateSemester(strategy, assignments, repository);
        Assert.That(restored.Expelled, Is.True);
        Assert.ThrowsAsync<InvalidOperationException>(() => restored.PlayDayAsync());
        Assert.That(strategy.Calls, Is.EqualTo(3));
        Assert.That(calls, Has.Count.EqualTo(18));
    }

    private static IEnumerable<Subject> QuestionsOn(DayResult day) =>
        day.Lessons.Where(lesson => lesson.Asked).Select(lesson => lesson.Subject);

    [Test]
    public async Task FilterStillSkipsEverythingAfterMissingAllSixLessonsOnDaySeven()
    {
        var semester = CreateSemester(new RuleFilterStrategy(), WithCoins((day, subject) => false));
        for (int day = 1; day <= 6; day++)
            Assert.That((await semester.PlayDayAsync()).Lessons.All(lesson => lesson.Attended), Is.True);

        var seventh = await semester.PlayDayAsync();
        Assert.That(seventh.Lessons.All(lesson => !lesson.Attended), Is.True);

        // За седьмой день WasAsked возвращает null по всем предметам.
        var eighth = await semester.PlayDayAsync();
        Assert.That(eighth.Lessons.All(lesson => !lesson.Attended), Is.True);
        Assert.That(eighth.Score, Is.EqualTo(20));
    }

    [Test]
    public async Task OneMorningPlanBeforeAllSixLessonsEvenWhenSkippingEverything()
    {
        var student = new TestStrategy { Plan = new bool[6] };
        var calls = new List<Subject>();
        var assignments = WithCoins((day, subject) =>
        {
            Assert.That(day, Is.EqualTo(1));
            Assert.That(student.Calls, Is.EqualTo(1));
            return false;
        }, calls);

        var result = await CreateSemester(student, assignments).PlayDayAsync();

        Assert.That(result.Lessons.All(lesson => !lesson.Attended), Is.True);
        Assert.That(result.Score, Is.EqualTo(7));
        Assert.That(calls, Is.EqualTo(Curriculum.Subjects));
        Assert.That(student.Calls, Is.EqualTo(1));
    }

    [TestCase(null)]
    [TestCase(5)]
    [TestCase(7)]
    public void InvalidPlanStopsBeforeAnyLesson(int? length)
    {
        var strategy = new TestStrategy { Plan = length.HasValue ? new bool[length.Value] : null! };
        var assignments = WithCoins((day, subject) => throw new AssertionException("Опрос не должен начаться."));
        var semester = CreateSemester(strategy, assignments);

        Assert.ThrowsAsync<InvalidOperationException>(() => semester.PlayDayAsync());
        Assert.That(semester.LastDay, Is.Null);
        Assert.That(semester.Score, Is.Zero);
    }

    [Test]
    public void SemesterNeedsOneTeacherForEverySubject()
    {
        var strategy = new TestStrategy();
        var assignments = WithCoins((day, subject) => false);
        Assert.Throws<ArgumentException>(() => CreateSemester(strategy, assignments.Take(5).ToList()));

        assignments[(int)English] = assignments[(int)Physics];
        Assert.Throws<ArgumentException>(() => CreateSemester(strategy, assignments));

        assignments[(int)English] = null!;
        Assert.Throws<ArgumentException>(() => Teacher.CreateAll(assignments, new History(new InMemoryDayRepository())));
    }

    [Test]
    public async Task LiveSemesterCanContinueBeyondDay100()
    {
        var semester = CreateSemester(new TestStrategy(), WithCoins((day, subject) => false));
        for (int day = 1; day <= 101; day++)
            Assert.That((await semester.PlayDayAsync()).Score, Is.EqualTo(day));
    }
}
