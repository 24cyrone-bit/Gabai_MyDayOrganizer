using Microsoft.AspNetCore.Http;

namespace PersonalManagement.Services;

public static class DemoClock
{
    public const string Username = "Gabai Demo";
    public const int DurationMinutes = 2880;
    private const string ElapsedKey = "DemoElapsed";
    private const string StartedKey = "DemoStarted";
    public static readonly DateTime Epoch = new(2030, 5, 6, 8, 0, 0, DateTimeKind.Local);

    public static bool IsDemo(ISession session) => session.GetString("AccountUsername") == Username;
    public static DateTime Now(ISession session) => IsDemo(session) ? Epoch.AddMinutes(Elapsed(session)) : DateTime.Now;

    public static (TimeSpan Wake, int FocusOffset) GetHours(HttpRequest request)
    {
        var values = request.Cookies["gabai-demo-hours"]?.Split('-');
        if (values is { Length: 2 } && int.TryParse(values[0], out var wake)
            && wake is >= 0 and < 1440 && wake % 15 == 0
            && int.TryParse(values[1], out var offset) && offset is >= 0 and <= 48)
            return (TimeSpan.FromMinutes(wake), offset);

        return (TimeSpan.FromHours(8), 8);
    }

    public static bool IsPlaying(ISession session) =>
        session.GetString(StartedKey) is not null && Elapsed(session) < DurationMinutes;

    private static double Elapsed(ISession session)
    {
        var milliseconds = session.GetInt32(ElapsedKey) ?? 0;
        if (long.TryParse(session.GetString(StartedKey), out var started))
            milliseconds += (int)Math.Clamp(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - started, 0, 120000);
        return Math.Min(DurationMinutes, milliseconds * .024);
    }

    public static void Control(ISession session, string command)
    {
        switch (command)
        {
            case "play" when !IsPlaying(session):
                if (Elapsed(session) >= DurationMinutes) session.Remove(ElapsedKey);
                session.SetString(StartedKey, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());
                break;
            case "pause":
                session.SetInt32(ElapsedKey, (int)Math.Round(Elapsed(session) / .024));
                session.Remove(StartedKey);
                break;
            case "reset":
                session.Remove(ElapsedKey);
                session.Remove(StartedKey);
                break;
        }
    }
}
