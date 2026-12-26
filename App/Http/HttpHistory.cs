namespace MasterOfSkips.App;

internal sealed class HttpHistory(IHttpClientFactory clients, int semesterId,
    LessonNotifications? notifications, CancellationToken token) : ISemesterHistory
{
    public static async Task CheckModeAsync(IHttpClientFactory clients, HistoryMode expected, CancellationToken token)
    {
        using var client = clients.CreateClient("History");
        var mode = await client.GetFromJsonAsync<HistoryMode>("mode", token);
        if (mode != expected)
            throw new InvalidOperationException($"App ожидает {expected}, сервис истории сообщил {mode}.");
    }

    private string DayUrl(int day) => $"semesters/{semesterId}/days/{day}";

    public async Task StartDayAsync(int day)
    {
        using var client = clients.CreateClient("History");
        using var response = await client.PostAsync(DayUrl(day), null, token);
        response.EnsureSuccessStatusCode();
    }

    public async Task<DayResult> FinishDayAsync(DayResult expected)
    {
        // В ЛР5 учителя уже дождались записи. В ЛР6 подтверждение приходит по очереди.
        if (notifications != null)
            await notifications.WaitAsync(semesterId, expected.Day, token);

        using var client = clients.CreateClient("History");
        using var response = await client.PutAsJsonAsync(DayUrl(expected.Day), expected, token);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DayResult>(AppServices.Json, token)
            ?? throw new InvalidDataException($"Нет подтверждения за день {expected.Day}.");
    }
}
