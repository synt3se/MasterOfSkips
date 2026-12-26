using static Subject;

namespace Domain.Tests;

public class StrategyTests
{
    private static readonly Subject[] NoQuestions = [];
    private readonly RuleFilterStrategy _filter = new RuleFilterStrategy();

    [TestCase(1, false, true, TestName = "В первый день фильтр посещает все пары")]
    [TestCase(6, false, true, TestName = "В шестой день фильтр ещё наблюдает")]
    [TestCase(7, false, false, TestName = "После шести тихих дней фильтр прогуливает всё")]
    [TestCase(7, true, true, TestName = "Если всегда спрашивают, фильтр посещает всё")]
    public void DecisionsWhenAllSubjectsHaveTheSameHistory(int day, bool alwaysAsked, bool filterAttends)
    {
        var all = Curriculum.Subjects.ToArray();
        var history = new Observations(day - 1, alwaysAsked ? all : NoQuestions);
        var expected = filterAttends ? all : NoQuestions;
        Assert.That(Plan(day, history), Is.EquivalentTo(expected));
    }

    [Test]
    public void FilterIdentifiesTheSubjectThatFollowsAnother([Values] Subject source)
    {
        var subjects = Curriculum.Subjects;
        var follower = subjects[((int)source + 1) % subjects.Count];
        var history = new Observations(2, new[] { source }, new[] { follower }, NoQuestions);

        Assert.That(Plan(7, history), Is.EquivalentTo(new[] { source }));
        history.Add(source);
        Assert.That(Plan(8, history), Is.EquivalentTo(new[] { source, follower }));
    }

    [Test]
    public void FilterKeepsXorWhenCopyCannotExplainTheQuestions()
    {
        var history = new Observations(2,
            new[] { Calculus },
            new[] { LinearAlgebra, DiscreteMath },
            new[] { Calculus, LinearAlgebra, DiscreteMath });
        Assert.That(Plan(7, history), Is.EquivalentTo(new[] { Calculus }));
    }

    private sealed class Observations : IReadOnlyStudentHistory
    {
        private readonly List<Subject[]> _days = [];

        public Observations(int repetitions, params Subject[][] days)
        {
            for (int cycle = 0; cycle < repetitions; cycle++)
                _days.AddRange(days);
        }

        public void Add(params Subject[] asked) => _days.Add(asked);

        public bool Attended(int day, Subject subject) => day > 0 && day <= _days.Count;

        public bool? WasAsked(int day, Subject subject)
        {
            Assert.That(day, Is.InRange(1, _days.Count));
            return _days[day - 1].Contains(subject);
        }
    }

    private Subject[] Plan(int day, IReadOnlyStudentHistory history)
    {
        var plan = _filter.DecideDay(day, history);
        Assert.That(plan, Has.Length.EqualTo(Curriculum.Subjects.Count));
        return Curriculum.Subjects.Where(subject => plan[(int)subject]).ToArray();
    }
}
