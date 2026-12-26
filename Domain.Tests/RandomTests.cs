using static Subject;

namespace Domain.Tests;

public class RandomTests
{
    [Test]
    public void FactoryUsesTheSelectedRulesAndParameters()
    {
        var random = new ScriptedRandomSource(
            RuleKind.Coin,
            RuleKind.Copy, English,
            RuleKind.Xor, Calculus, ScriptedRandomSource.FirstAvailable);
        var coin = new TestCoin(day => true);
        var factory = new RandomAssignmentFactory(random, subject =>
        {
            Assert.That(subject, Is.EqualTo(Physics));
            return coin;
        });

        var toss = (CoinRule)factory.Create(Physics).Rule;
        var copy = (CopyRule)factory.Create(Calculus).Rule;
        var xor = (XorRule)factory.Create(English).Rule;

        Assert.That(toss.Coin, Is.SameAs(coin));
        Assert.That(copy.Source, Is.EqualTo(English));
        Assert.That(xor.First, Is.EqualTo(Calculus));
        Assert.That(xor.Second, Is.EqualTo(LinearAlgebra));
    }

    [Test]
    public void SeedReproducesEveryAssignment()
    {
        var assignments = RandomAssignmentFactory.FromSeed(42).CreateAll();
        var replay = RandomAssignmentFactory.FromSeed(42).CreateAll();
        Assert.That(replay.Select(assignment => assignment.Subject), Is.EqualTo(Curriculum.Subjects));
        var expectedTypes = assignments.Select(assignment => assignment.Rule.GetType());
        Assert.That(replay.Select(assignment => assignment.Rule.GetType()), Is.EqualTo(expectedTypes));
        Assert.That(replay, Is.EqualTo(assignments).UsingPropertiesComparer());
    }

    [Test]
    public void PicksFollowTheSeedWithoutChangingTheOptions()
    {
        var random = new SeededRandomSource(13);
        var options = new[] { Physics, English, Calculus };
        var picks = PickTen(random, options);

        Assert.That(PickTen(new SeededRandomSource(13), options), Is.EqualTo(picks));
        Assert.That(picks.All(pick => options.Contains(pick)), Is.True);
        Assert.That(picks.Distinct().Count(), Is.GreaterThan(1));
        Assert.That(PickTen(new SeededRandomSource(14), options), Is.Not.EqualTo(picks));
        Assert.That(options, Is.EqualTo(new[] { Physics, English, Calculus }));
        Assert.Throws<ArgumentException>(() => random.Pick(Array.Empty<Subject>()));
        Assert.Throws<ArgumentNullException>(() => random.Pick<Subject>(null!));
    }

    private static Subject[] PickTen(SeededRandomSource random, Subject[] options) =>
        Enumerable.Range(1, 10).Select(i => random.Pick(options)).ToArray();

    [Test]
    public void EachCoinRepeatsItsOwnAnswerRegardlessOfCallOrder()
    {
        var physics = new SeededCoin(13, Physics);
        var english = new SeededCoin(13, English);
        bool firstThrow = physics.Flip(7);
        physics.Flip(8);
        english.Flip(7);

        Assert.That(physics.Flip(7), Is.EqualTo(firstThrow));
        Assert.That(new SeededCoin(13, Physics).Flip(7), Is.EqualTo(firstThrow));
        Assert.That(Enumerable.Range(1, 10).Select(physics.Flip),
            Is.Not.EqualTo(Enumerable.Range(1, 10).Select(english.Flip)));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.Flip(0));
    }
}
