namespace MasterOfSkips.App;

internal static class SemesterFactory
{
    public static Semester CreateLocal(int seed, ISkipStrategy strategy)
    {
        var history = new History(new InMemoryDayRepository());
        var assignments = RandomAssignmentFactory.FromSeed(seed).CreateAll();
        return new Semester(strategy, Teacher.CreateAll(assignments, history), history, []);
    }

    public static async Task<(Semester Semester, int? SaveId)> CreateAsync(
        Command command, IServiceProvider services, CancellationToken token)
    {
        var (strategyKey, strategy) = services.GetRequiredService<RegisteredStrategy>();
        if (command.Profile == "local") return (CreateLocal(command.Seed, strategy), null);

        var repository = services.GetRequiredService<SemesterRepository>();
        var save = await PrepareSaveAsync(command, repository, strategyKey);
        if (command.Profile == "db")
        {
            var history = new History(repository.GetDayRepository(save.Id));
            var teachers = Teacher.CreateAll(save.Assignments, history);
            return (new Semester(strategy, teachers, history, save.Days), save.Id);
        }

        var clients = services.GetRequiredService<IHttpClientFactory>();
        var notifications = command.UsesQueue ? services.GetRequiredService<LessonNotifications>() : null;
        var httpHistory = new HttpHistory(clients, save.Id, notifications, token);
        var httpTeachers = HttpTeacher.CreateAll(clients, save.Id, token);
        return (new Semester(strategy, httpTeachers, httpHistory, save.Days), save.Id);
    }

    private static async Task<SavedSemester> PrepareSaveAsync(Command command, SemesterRepository repository, string strategyKey)
    {
        if (command.Profile == "db") await repository.InitializeAsync();
        if (command.SaveId.HasValue)
        {
            var save = await repository.LoadAsync(command.SaveId.Value);
            CheckResume(save, strategyKey);
            return save;
        }

        var assignments = RandomAssignmentFactory.FromSeed(command.Seed).CreateAll();
        return await repository.CreateAsync(command.Seed, strategyKey, assignments);
    }

    public static void CheckResume(SavedSemester save, string strategyKey)
    {
        if (SemesterRunner.IsFinished(save.Days.LastOrDefault()))
            throw new InvalidOperationException($"Семестр {save.Id} уже завершён.");
        if (save.Strategy != strategyKey)
            throw new InvalidOperationException($"Недоступная версия стратегии: {save.Strategy}.");
    }
}
