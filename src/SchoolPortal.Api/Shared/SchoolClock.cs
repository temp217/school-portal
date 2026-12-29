namespace SchoolPortal.Api.Shared;

/// <summary>Times are saved in UTC, but a school day is a date in Lagos.</summary>
public sealed class SchoolClock(TimeProvider time)
{
    private static readonly TimeZoneInfo Lagos = TimeZoneInfo.FindSystemTimeZoneById("Africa/Lagos");

    public DateTimeOffset Now => time.GetUtcNow();
    public DateOnly Today => DateOnly.FromDateTime(ToLagos(Now).DateTime);

    public static DateTimeOffset ToLagos(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, Lagos);

    /// <summary>The start of the day and the start of the next one, in UTC.</summary>
    public static (DateTimeOffset From, DateTimeOffset Until) DayInUtc(DateOnly date) =>
        (StartOf(date), StartOf(date.AddDays(1)));

    private static DateTimeOffset StartOf(DateOnly date) =>
        new(TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), Lagos), TimeSpan.Zero);
}
