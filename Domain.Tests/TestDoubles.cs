namespace Domain.Tests;

internal sealed class TestCoin(Func<int, bool> flip) : ICoin
{
    public bool Flip(int day) => flip(day);
}

internal static class TestData
{
    public static Semester CreateSemester(ISkipStrategy strategy, IReadOnlyList<TeacherAssignment> assignments,
        InMemoryDayRepository? repository = null)
    {
        repository ??= new InMemoryDayRepository();
        var history = new History(repository);
        var teachers = Teacher.CreateAll(assignments, history);
        return new Semester(strategy, teachers, history, repository.LoadCompletedDays());
    }

    public static bool[] AttendExcept(params Subject[] skipped) =>
        Curriculum.Subjects.Select(subject => !skipped.Contains(subject)).ToArray();

    public static TeacherAssignment[] WithCoins(Func<int, Subject, bool> ask, List<Subject>? calls = null)
    {
        var assignments = new List<TeacherAssignment>();
        foreach (var subject in Curriculum.Subjects)
        {
            var coin = new TestCoin(day =>
            {
                calls?.Add(subject);
                return ask(day, subject);
            });
            assignments.Add(new TeacherAssignment(subject, new CoinRule(coin)));
        }
        return assignments.ToArray();
    }
}

internal sealed class TestStrategy : ISkipStrategy
{
    public string Name => "Заданный план";
    public bool[] Plan { get; set; } = TestData.AttendExcept();
    public int Calls { get; private set; }
    public IReadOnlyStudentHistory History { get; private set; } = null!;

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        Calls++;
        History = history;
        return Plan;
    }
}
