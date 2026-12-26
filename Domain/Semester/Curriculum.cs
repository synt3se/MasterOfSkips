namespace MasterOfSkips.Domain;

public static class Curriculum
{
    public const int SemesterLengthDays = 100;
    public static IReadOnlyList<Subject> Subjects { get; } = Array.AsReadOnly(Enum.GetValues<Subject>());

    internal static bool[] AttendAll() => Enumerable.Repeat(true, Subjects.Count).ToArray();

    internal static Subject CheckSubject(Subject subject)
    {
        if (!Enum.IsDefined(subject)) throw new ArgumentOutOfRangeException(nameof(subject));
        return subject;
    }
}
