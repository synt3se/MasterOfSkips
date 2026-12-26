namespace MasterOfSkips.TeacherService;

internal sealed class Yesterday(IReadOnlyList<Subject> asked) : ITeacherHistory
{
    public Task<IReadOnlyList<Subject>> GetSubjectsAskedYesterdayAsync(int today) => Task.FromResult(asked);
}
