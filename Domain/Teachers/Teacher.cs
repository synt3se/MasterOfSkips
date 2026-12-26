namespace MasterOfSkips.Domain;

public interface ITeacher
{
    Subject Subject { get; }
    Task<LessonResult> ConductLessonAsync(int day, bool attended);
}

public sealed class Teacher(TeacherAssignment assignment, ITeacherHistory history, ILessonReporter reporter) : ITeacher
{
    public Subject Subject => assignment.Subject;

    public static IReadOnlyList<ITeacher> CreateAll(IReadOnlyList<TeacherAssignment> assignments, History history)
    {
        if (assignments.Any(assignment => assignment == null))
            throw new ArgumentException("В списке отсутствует назначение.", nameof(assignments));

        return assignments.Select(assignment => new Teacher(assignment, history, history)).ToArray();
    }

    public async Task<LessonResult> ConductLessonAsync(int day, bool attended)
    {
        var askedYesterday = await history.GetSubjectsAskedYesterdayAsync(day);
        bool asked = assignment.Rule.ShouldAsk(day, askedYesterday);
        var lesson = new LessonResult(Subject, attended, asked);

        await reporter.ReportLessonResultAsync(day, lesson);
        return lesson;
    }
}
