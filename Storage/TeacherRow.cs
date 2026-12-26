namespace MasterOfSkips.Storage;

internal sealed class TeacherRow
{
    public int SemesterId { get; init; }
    public Subject Subject { get; init; }
    public RuleKind Kind { get; init; }
    public Subject? First { get; init; }
    public Subject? Second { get; init; }

    public static TeacherRow FromAssignment(TeacherAssignment assignment, int seed)
    {
        var rule = TeacherRuleData.FromAssignment(assignment);
        if (rule.Kind == RuleKind.Coin && rule.Seed != seed)
            throw new InvalidDataException($"Монетка по {assignment.Subject} не соответствует семестру.");

        return new TeacherRow { Subject = assignment.Subject, Kind = rule.Kind, First = rule.First, Second = rule.Second };
    }

    public TeacherRuleData ReadRule(int seed) =>
        new TeacherRuleData(Kind, Kind == RuleKind.Coin ? seed : null, First, Second);
}
