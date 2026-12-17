using System;
using System.Globalization;

namespace ArrowQuest.Data
{
    /// <summary>Time source abstraction so date-based rules (daily reward, ad caps) are testable.</summary>
    public interface IClock
    {
        DateTime Now { get; }
    }

    public sealed class DeviceClock : IClock
    {
        public DateTime Now => DateTime.Now;
    }

    public sealed class ManualClock : IClock
    {
        public DateTime Now { get; set; }
        public ManualClock(DateTime now) { Now = now; }
        public void Advance(TimeSpan by) => Now = Now + by;
    }

    public static class DateKeys
    {
        public const string Format = "yyyy-MM-dd";

        public static string ToKey(DateTime date) => date.Date.ToString(Format, CultureInfo.InvariantCulture);

        public static bool TryParse(string key, out DateTime date) =>
            DateTime.TryParseExact(key, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

        public static long ToUnixSeconds(DateTime t) =>
            (long)(t.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
    }
}
