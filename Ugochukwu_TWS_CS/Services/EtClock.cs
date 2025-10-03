using System;

namespace Ugochukwu_TWS_CS.Services
{
    /// <summary>
    /// Eastern Time (ET) clock utilities with DST awareness.
    /// Works on Windows ("Eastern Standard Time") and Linux/macOS ("America/New_York").
    /// Prefer using the DateTimeOffset-based methods to avoid DST bugs.
    /// </summary>
    public sealed class EtClock
    {
        // Instance ET zone (resolved once per EtClock)
        private readonly TimeZoneInfo _et;

        public EtClock()
        {
            _et = TryFindEtTimeZone();
        }

        /// <summary>Resolved ET zone for this instance.</summary>
        public TimeZoneInfo EtZone => _et;

        // ------------------------------
        // Static convenience properties
        // ------------------------------

        /// <summary>
        /// Current instant in Eastern Time (DST-aware).
        /// </summary>
        public static DateTimeOffset NowEt
        {
            get
            {
                var et = TryFindEtTimeZone();
                return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, et);
            }
        }

        /// <summary>
        /// Today's date in Eastern Time (no time component).
        /// Use with CreateEtDateTime(...) to build anchors like 04:00 / 09:30 ET.
        /// </summary>
        public static DateTime TodayEt => NowEt.Date;

        // ------------------------------
        // Instance conversion helpers
        // ------------------------------

        /// <summary>
        /// Convert a Unix epoch (seconds) to a DateTimeOffset in ET.
        /// </summary>
        public DateTimeOffset FromEpochSecondsToEt(long epochSeconds)
        {
            var utc = DateTimeOffset.FromUnixTimeSeconds(epochSeconds);
            return TimeZoneInfo.ConvertTime(utc, _et);
        }

        /// <summary>
        /// Convert a UTC DateTime (Kind=Utc recommended) to ET.
        /// </summary>
        public DateTimeOffset FromUtc(DateTime utc)
        {
            // Ensure it's treated as UTC
            if (utc.Kind != DateTimeKind.Utc)
                utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);

            return TimeZoneInfo.ConvertTime(new DateTimeOffset(utc), _et);
        }

        /// <summary>
        /// Convert a UTC DateTimeOffset to ET.
        /// </summary>
        public DateTimeOffset FromUtc(DateTimeOffset utc)
        {
            // Safety: normalize to UTC before converting
            var normalized = utc.ToUniversalTime();
            return TimeZoneInfo.ConvertTime(normalized, _et);
        }

        /// <summary>
        /// Convert an ET DateTimeOffset to UTC.
        /// </summary>
        public DateTimeOffset ToUtc(DateTimeOffset et)
        {
            // If caller passes a non-ET offset, this still converts correctly.
            return et.ToUniversalTime();
        }

        /// <summary>
        /// Create an ET DateTimeOffset for a given ET date and time-of-day (DST-aware).
        /// </summary>
        public DateTimeOffset CreateEtDateTime(DateTime etDate, TimeSpan timeOfDay)
        {
            var local = new DateTime(etDate.Year, etDate.Month, etDate.Day,
                                     timeOfDay.Hours, timeOfDay.Minutes, timeOfDay.Seconds,
                                     DateTimeKind.Unspecified);
            var offset = _et.GetUtcOffset(local);
            return new DateTimeOffset(local, offset);
        }

        /// <summary>
        /// Align an ET timestamp down to the nearest bar boundary of the given barSize.
        /// </summary>
        public DateTimeOffset AlignToBarStart(DateTimeOffset etTime, TimeSpan barSize)
        {
            // Preserve ET offset while truncating to bar boundary.
            var ticks = etTime.Ticks / barSize.Ticks * barSize.Ticks;
            return new DateTimeOffset(ticks, etTime.Offset);
        }

        /// <summary>
        /// Parse "HH:mm" (24h) into a TimeSpan (e.g., "09:30" -> 09:30:00).
        /// </summary>
        public static TimeSpan ParseHm(string hhmm)
        {
            var parts = hhmm.Split(':');
            return new TimeSpan(int.Parse(parts[0]), int.Parse(parts[1]), 0);
        }

        // ------------------------------
        // Time zone resolution
        // ------------------------------

        /// <summary>
        /// Robustly resolve the Eastern Time zone on all platforms.
        /// </summary>
        private static TimeZoneInfo TryFindEtTimeZone()
        {
            // Windows ID
            try { return TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"); } catch { }

            // IANA (Linux/macOS)
            try { return TimeZoneInfo.FindSystemTimeZoneById("America/New_York"); } catch { }

            // Last resort (NOT DST-aware; only as a fallback)
            return TimeZoneInfo.CreateCustomTimeZone("CustomET", TimeSpan.FromHours(-5), "ET", "ET");
        }
    }
}
