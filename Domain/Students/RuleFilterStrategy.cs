namespace MasterOfSkips.Domain;

public sealed class RuleFilterStrategy : ISkipStrategy
{
    private const int ObservationDays = 6;
    private static readonly List<ITeacherRule> PossibleRules = CreatePossibleRules();

    public string Name => "Отбрасывать неподходящие правила";

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        if (day <= ObservationDays)
            return Curriculum.AttendAll();

        // В день 1 у преподавателей ещё нет вчерашних вопросов.
        var askedByDay = new List<Subject[]> { Array.Empty<Subject>() };
        for (int pastDay = 1; pastDay < day; pastDay++)
        {
            // Если семестр продолжается, на пропущенных занятиях не спрашивали.
            var asked = Curriculum.Subjects.Where(s => history.WasAsked(pastDay, s) == true);
            askedByDay.Add(asked.ToArray());
        }

        return Curriculum.Subjects.Select(s => ShouldAttend(s, day, askedByDay)).ToArray();
    }

    private static bool ShouldAttend(Subject subject, int today, IReadOnlyList<Subject[]> askedByDay)
    {
        var candidates = new List<ITeacherRule>(PossibleRules);
        for (int day = 1; day < today; day++)
        {
            bool asked = askedByDay[day].Contains(subject);
            var yesterday = askedByDay[day - 1];
            candidates.RemoveAll(rule => rule.ShouldAsk(day, yesterday) != asked);
            if (candidates.Count == 0) return true; // Осталась только монетка.
        }

        return candidates.Any(rule => rule.ShouldAsk(today, askedByDay[today - 1]));
    }

    private static List<ITeacherRule> CreatePossibleRules()
    {
        var rules = new List<ITeacherRule>();
        foreach (var first in Curriculum.Subjects)
        {
            rules.Add(new CopyRule(first));
            foreach (var second in Curriculum.Subjects)
                if (first < second) // XOR(A, B) и XOR(B, A) дают один ответ.
                    rules.Add(new XorRule(first, second));
        }
        return rules;
    }
}
