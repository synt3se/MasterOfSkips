namespace Domain.Tests;

internal sealed class ScriptedRandomSource(params object[] choices) : IRandomSource
{
    public static readonly object FirstAvailable = new object();
    private readonly Queue<object> _choices = new Queue<object>(choices);

    public T Pick<T>(IReadOnlyList<T> options)
    {
        var choice = _choices.Dequeue();
        if (choice == FirstAvailable) return options[0];

        Assert.That(options, Does.Contain(choice));
        return (T)choice;
    }
}
