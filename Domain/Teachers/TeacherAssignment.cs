namespace MasterOfSkips.Domain;

public sealed record TeacherAssignment
{
    public Subject Subject { get; }
    public ITeacherRule Rule { get; }

    public TeacherAssignment(Subject subject, ITeacherRule rule)
    {
        Subject = Curriculum.CheckSubject(subject);
        Rule = rule ?? throw new ArgumentNullException(nameof(rule));
    }
}