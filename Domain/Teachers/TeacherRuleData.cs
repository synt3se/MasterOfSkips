namespace MasterOfSkips.Domain;

// Один формат параметров для сохранения и передачи правила преподавателю.
public sealed record TeacherRuleData(RuleKind Kind, int? Seed, Subject? First, Subject? Second)
{
    public static TeacherRuleData FromAssignment(TeacherAssignment assignment)
    {
        if (assignment.Rule is CopyRule copy)
            return new TeacherRuleData(RuleKind.Copy, null, copy.Source, null);
        if (assignment.Rule is XorRule xor)
            return new TeacherRuleData(RuleKind.Xor, null, xor.First, xor.Second);
        if (assignment.Rule is CoinRule coin && coin.Coin is SeededCoin seeded && seeded.Subject == assignment.Subject)
            return new TeacherRuleData(RuleKind.Coin, seeded.Seed, null, null);

        throw new InvalidDataException($"Нельзя сохранить правило по предмету {assignment.Subject}.");
    }

    public TeacherAssignment ToAssignment(Subject subject)
    {
        if (Kind == RuleKind.Coin && Seed.HasValue && First == null && Second == null)
            return new TeacherAssignment(subject, new CoinRule(new SeededCoin(Seed.Value, subject)));
        if (Kind == RuleKind.Copy && Second == null)
            return new TeacherAssignment(subject, new CopyRule(ReadSource(First)));
        if (Kind == RuleKind.Xor && First != Second)
            return new TeacherAssignment(subject, new XorRule(ReadSource(First), ReadSource(Second)));

        throw new InvalidDataException($"Некорректное правило по предмету {subject}.");
    }

    private static Subject ReadSource(Subject? source)
    {
        if (source == null || !Enum.IsDefined(source.Value))
            throw new InvalidDataException("Некорректный источник правила преподавателя.");
        return source.Value;
    }
}
