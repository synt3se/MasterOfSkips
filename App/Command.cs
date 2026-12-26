namespace MasterOfSkips.App;

internal sealed record Command(string Profile, string Name, int Days, int Seed = 13, int? SaveId = null)
{
    public bool UsesQueue => Profile == "queue";
    public bool IsRemote => Profile == "network" || UsesQueue;
    public bool IsLive => Name == "live";

    public static Command Parse(string[] args, string? profile)
    {
        profile ??= "local";
        bool local = profile == "local";
        if (!local && profile != "db" && profile != "network" && profile != "queue")
            throw new ArgumentException($"Неизвестный профиль {profile}.");

        string name = args.FirstOrDefault() ?? "new";
        bool withNumber = args.Length == 2 || args.Length == 3;
        bool valid = name switch
        {
            "new" => withNumber || (local && args.Length == 0),
            "resume" => !local && withNumber,
            "live" => local && args.Length <= 2,
            "stats" => local && args.Length == 1,
            _ => false
        };
        if (!valid) throw new ArgumentException(local
            ? "Для local доступны new <seed> [дни], live [seed] и stats."
            : "Доступны new <seed> [дни] и resume <id> [дни].");

        int days = Curriculum.SemesterLengthDays;
        if (args.Length == 3 && (!int.TryParse(args[2], out days) || days < 1))
            throw new ArgumentException("Число дней должно быть положительным.");
        if (args.Length < 2) return new Command(profile, name, days);
        if (!int.TryParse(args[1], out int number))
            throw new ArgumentException("Укажите целое число для seed или номера семестра.");
        if (name != "resume") return new Command(profile, name, days, Seed: number);
        if (number < 1) throw new ArgumentException("Номер семестра должен быть положительным.");
        return new Command(profile, name, days, SaveId: number);
    }
}
