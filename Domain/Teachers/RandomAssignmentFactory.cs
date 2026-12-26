namespace MasterOfSkips.Domain;

public enum RuleKind { Coin, Copy, Xor }

public sealed class RandomAssignmentFactory(IRandomSource random, Func<Subject, ICoin> createCoin)
{
    public static RandomAssignmentFactory FromSeed(int seed) =>
        new RandomAssignmentFactory(new SeededRandomSource(seed), subject => new SeededCoin(seed, subject));

    public IReadOnlyList<TeacherAssignment> CreateAll() => Curriculum.Subjects.Select(Create).ToArray();

    public TeacherAssignment Create(Subject subject)
    {
        Curriculum.CheckSubject(subject);
        var kind = random.Pick(Enum.GetValues<RuleKind>());
        ITeacherRule rule = kind switch
        {
            RuleKind.Coin => new CoinRule(createCoin(subject)),
            RuleKind.Copy => new CopyRule(random.Pick(Curriculum.Subjects)),
            RuleKind.Xor => CreateXorRule(),
            _ => throw new InvalidOperationException($"Неизвестный вид правила: {kind}.")
        };
        return new TeacherAssignment(subject, rule);
    }

    private XorRule CreateXorRule()
    {
        var remaining = Curriculum.Subjects.ToList();
        var first = random.Pick(remaining);
        remaining.Remove(first);
        var second = random.Pick(remaining);
        return new XorRule(first, second);
    }
}
