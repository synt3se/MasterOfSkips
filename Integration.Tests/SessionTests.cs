using MasterOfSkips.App;
using MasterOfSkips.Storage;

namespace MasterOfSkips.Integration.Tests;

public class SessionTests
{
    [TestCase("local", "run", "13")]
    [TestCase("local", "resume", "7")]
    [TestCase("db", "new", "abc")]
    [TestCase("db", "resume", "0")]
    [TestCase("network", "live", "13")]
    public void InvalidCommandsFailBeforeStartingServices(string profile, string name, string number)
    {
        Assert.Throws<ArgumentException>(() => Command.Parse([name, number], profile));
    }

    [Test]
    public void OnlyLocalHasADefaultGame()
    {
        Assert.That(Command.Parse([], null), Is.EqualTo(Command.Parse(["new", "13"], "local")));
        Assert.That(Command.Parse(["new", "-7"], "db").Seed, Is.EqualTo(-7));
        Assert.That(Command.Parse(["resume", "7"], "db").SaveId, Is.EqualTo(7));
        Assert.Throws<ArgumentException>(() => Command.Parse([], "db"));
        Assert.Throws<ArgumentException>(() => Command.Parse(["new", "13", "0"], "queue"));
    }

    [Test]
    public void ResumeRejectsFinishedOrIncompatibleSavesBeforePlanning()
    {
        var lessons = Curriculum.Subjects.Select(s => new LessonResult(s, true, false)).ToArray();
        var last = new DayResult(100, lessons, 100, false);
        lessons[0] = new LessonResult(Subject.Calculus, false, true);
        var expelled = new DayResult(1, lessons, 0, true);

        var save = new SavedSemester(1, 13, "v1", [], []);
        SemesterFactory.CheckResume(save, "v1");
        Assert.Throws<InvalidOperationException>(() => SemesterFactory.CheckResume(save with { Days = [last] }, "v1"));
        Assert.Throws<InvalidOperationException>(() => SemesterFactory.CheckResume(save with { Days = [expelled] }, "v1"));
        Assert.Throws<InvalidOperationException>(() => SemesterFactory.CheckResume(save, "v2"));
    }

    [Test]
    public async Task DayLimitAppliesToAllRunsTogether()
    {
        var semester = SemesterFactory.CreateLocal(13, new RuleFilterStrategy());
        await SemesterRunner.PlayDaysAsync(semester, 98);

        var final = await SemesterRunner.PlayDaysAsync(semester, 3);

        Assert.That(final.Day, Is.EqualTo(Curriculum.SemesterLengthDays));
        Assert.ThrowsAsync<InvalidOperationException>(() => SemesterRunner.PlayDaysAsync(semester, 1));
    }
}
