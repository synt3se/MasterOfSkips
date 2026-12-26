using static Subject;

namespace Domain.Tests;

public class TeacherRuleTests
{
    [Test]
    public void CoinFollowsTheTossForEachDay()
    {
        bool[] tosses = { true, false, true };
        var rule = new CoinRule(new TestCoin(day => tosses[day - 1]));

        Assert.That(rule.ShouldAsk(1, []), Is.True);
        Assert.That(rule.ShouldAsk(2, [Physics]), Is.False);
        Assert.That(rule.ShouldAsk(3, []), Is.True);
    }

    [Test]
    public void CopyFollowsOnlyItsSource([Values] Subject source)
    {
        var rule = new CopyRule(source);
        var others = Curriculum.Subjects.Where(subject => subject != source).ToArray();

        Assert.That(rule.ShouldAsk(1, []), Is.False);
        Assert.That(rule.ShouldAsk(2, [source]), Is.True);
        Assert.That(rule.ShouldAsk(3, others), Is.False);
    }

    [Test]
    public void XorAsksWhenExactlyOneSourceAskedYesterday()
    {
        var rule = new XorRule(Physics, English);

        Assert.That(rule.ShouldAsk(1, []), Is.False);
        Assert.That(rule.ShouldAsk(2, [Physics]), Is.True);
        Assert.That(rule.ShouldAsk(3, [English]), Is.True);
        Assert.That(rule.ShouldAsk(4, [Physics, English]), Is.False);
    }

    [Test]
    public void XorRequiresDifferentSubjects() =>
        Assert.Throws<ArgumentException>(() => new XorRule(Physics, Physics));
}
