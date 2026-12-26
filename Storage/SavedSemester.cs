namespace MasterOfSkips.Storage;

public sealed record SavedSemester(int Id, int Seed, string Strategy,
    IReadOnlyList<TeacherAssignment> Assignments, IReadOnlyList<DayResult> Days);
