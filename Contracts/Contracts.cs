#pragma warning disable CA1050 // Общий раннер ожидает эти типы в глобальном пространстве имён.
public enum Subject
{
    Calculus, LinearAlgebra, DiscreteMath, Programming, Physics, English
}

public interface ISkipStrategy
{
    string Name { get; }
    // План фиксируется утром. Индекс соответствует Subject, true означает посещение.
    bool[] DecideDay(int day, IReadOnlyStudentHistory history);
}

public interface IReadOnlyStudentHistory
{
    bool Attended(int day, Subject subject);
    // Дни нумеруются с единицы. Пока наблюдения нет, в том числе при прогуле, ответ равен null.
    bool? WasAsked(int day, Subject subject);
}
