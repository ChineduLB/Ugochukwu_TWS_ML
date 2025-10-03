using System;
using System.Collections.Generic;
using System.Linq;
using Ugochukwu_TWS_CS.Model;

namespace Ugochukwu_TWS_CS.Services
{
    public static class MarketClock
    {
        private static readonly TimeZoneInfo EtTz = GetEasternTimeZone();

        /// <summary>
        /// Returns elapsed TimeSpan since 9:30 ET (regular hours) or null if
        /// not a regular trading day or outside 9:30–16:00 ET.
        /// </summary>
        public static TimeSpan? TimeSinceRegularOpenEt(DateTime nowEt)
        {
            if (!IsRegularTradingDay(nowEt.Date)) return null;

            var openEt = new DateTime(nowEt.Year, nowEt.Month, nowEt.Day, 9, 30, 0, DateTimeKind.Unspecified);
            var closeEt = new DateTime(nowEt.Year, nowEt.Month, nowEt.Day, 16, 0, 0, DateTimeKind.Unspecified);

            if (nowEt < openEt || nowEt >= closeEt) return null;

            return nowEt - openEt; // TimeSpan since open
        }

        /// <summary>
        /// UTC overload: converts to ET and delegates to TimeSinceRegularOpenEt.
        /// </summary>
        public static TimeSpan? TimeSinceRegularOpenUtc(DateTime utcNow)
        {
            var nowEt = TimeZoneInfo.ConvertTimeFromUtc(utcNow, EtTz);
            return TimeSinceRegularOpenEt(nowEt);
        }


        // Public: minutes since 9:30 ET, or null if not in regular session.
        public static int? MinutesSinceRegularOpenUtc(DateTime utcNow)
        {
            var nowEt = TimeZoneInfo.ConvertTimeFromUtc(utcNow, EtTz);

            if (!IsRegularTradingDay(nowEt.Date)) return null;

            var openEt = new DateTime(nowEt.Year, nowEt.Month, nowEt.Day, 9, 30, 0, DateTimeKind.Unspecified);
            var closeEt = new DateTime(nowEt.Year, nowEt.Month, nowEt.Day, 16, 0, 0, DateTimeKind.Unspecified);

            if (nowEt < openEt || nowEt >= closeEt) return null;

            var minutes = (int)Math.Floor((nowEt - openEt).TotalMinutes);
            return minutes >= 0 ? minutes : null;
        }

        // Overload if you already have ET time
        public static int? MinutesSinceRegularOpenEt(DateTime nowEt)
        {
            if (!IsRegularTradingDay(nowEt.Date)) return null;

            var openEt = new DateTime(nowEt.Year, nowEt.Month, nowEt.Day, 9, 30, 0, DateTimeKind.Unspecified);
            var closeEt = new DateTime(nowEt.Year, nowEt.Month, nowEt.Day, 16, 0, 0, DateTimeKind.Unspecified);

            if (nowEt < openEt || nowEt >= closeEt) return null;

            return (int)Math.Floor((nowEt - openEt).TotalMinutes);
        }

        // ---------- Internals ----------

        private static TimeZoneInfo GetEasternTimeZone()
        {
            // Windows vs Linux/macOS ids
            try { return TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"); } // Windows
            catch { return TimeZoneInfo.FindSystemTimeZoneById("America/New_York"); }   // IANA
        }

        private static bool IsRegularTradingDay(DateTime etDate)
        {
            // Weekend?
            if (etDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                return false;

            // NYSE holiday set for the year
            var holidays = GetNyseHolidays(etDate.Year);
            return !holidays.Contains(etDate.Date);
        }

        // Minimal NYSE holiday set (observed rules):
        private static HashSet<DateTime> GetNyseHolidays(int year)
        {
            var set = new HashSet<DateTime>();

            // Observed helper: if Sat -> observed Fri; if Sun -> observed Mon
            DateTime Observed(DateTime d) =>
                d.DayOfWeek switch
                {
                    DayOfWeek.Saturday => d.AddDays(-1),
                    DayOfWeek.Sunday => d.AddDays(1),
                    _ => d
                };

            // Fixed + observed
            set.Add(Observed(new DateTime(year, 1, 1)));   // New Year's Day
            set.Add(NthWeekdayOfMonth(year, 1, DayOfWeek.Monday, 3));  // MLK Day (3rd Mon Jan)
            set.Add(NthWeekdayOfMonth(year, 2, DayOfWeek.Monday, 3));  // Presidents’ Day (3rd Mon Feb)
            set.Add(LastWeekdayOfMonth(year, 5, DayOfWeek.Monday));    // Memorial Day (last Mon May)
            set.Add(Observed(new DateTime(year, 6, 19)));  // Juneteenth
            set.Add(Observed(new DateTime(year, 7, 4)));   // Independence Day
            set.Add(NthWeekdayOfMonth(year, 9, DayOfWeek.Monday, 1));  // Labor Day (1st Mon Sep)
            set.Add(NthWeekdayOfMonth(year, 11, DayOfWeek.Thursday, 4)); // Thanksgiving (4th Thu Nov)
            set.Add(Observed(new DateTime(year, 12, 25))); // Christmas

            // Good Friday (NYSE closed)
            var easter = EasterSunday(year);
            set.Add(easter.AddDays(-2));

            // NOTE: Early-closes (e.g., day after Thanksgiving, July 3 sometimes) are NOT full holidays.
            return set;
        }

        private static DateTime NthWeekdayOfMonth(int year, int month, DayOfWeek day, int n)
        {
            var first = new DateTime(year, month, 1);
            int offset = ((int)day - (int)first.DayOfWeek + 7) % 7;
            return first.AddDays(offset + 7 * (n - 1));
        }

        private static DateTime LastWeekdayOfMonth(int year, int month, DayOfWeek day)
        {
            var last = new DateTime(year, month, DateTime.DaysInMonth(year, month));
            int offset = ((int)last.DayOfWeek - (int)day + 7) % 7;
            return last.AddDays(-offset);
        }

        // Anonymous Gregorian algorithm
        private static DateTime EasterSunday(int year)
        {
            int a = year % 19;
            int b = year / 100;
            int c = year % 100;
            int d = b / 4;
            int e = b % 4;
            int f = (b + 8) / 25;
            int g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4;
            int k = c % 4;
            int l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451;
            int month = (h + l - 7 * m + 114) / 31;
            int day = ((h + l - 7 * m + 114) % 31) + 1;
            return new DateTime(year, month, day);
        }

        public static bool IsWeekEnd()
        {
            // if Weekend Return True
            DayOfWeek dateNow = TimeHelper.EstNow.DayOfWeek;
            if ((dateNow == DayOfWeek.Saturday) || (dateNow == DayOfWeek.Sunday))
                return true;
            return false;
        }

        public static bool IsOutSideTradingHours()
        {
            // if Weekend Return True
            return IswithingTradingHours() == false;
        }

        public static bool IsBetween937and4pm()
        {
            // if Weekend Return True
            if (IsWeekEnd())
                return false;

            TimeSpan timenow = TimeHelper.EstNow.TimeOfDay;
            TimeSpan OpeningTime = new TimeSpan(09, 37, 00);
            TimeSpan closingTime = new TimeSpan(16, 00, 00);

            return timenow >= OpeningTime && timenow <= closingTime;

        }

        /// <summary>
        /// Between 9.30(7)  to 11am 
        /// and 3:00pm to 4.00pm
        /// </summary>
        /// <returns></returns>
        public static bool IsPowerTradingHours()
        {
            // Power Trading Hour and Morning Trades Hours
            var nowEastern = TimeHelper.EstNow;

            return (nowEastern.Hour == 9 && nowEastern.Minute >= 37) ||
                   (nowEastern.Hour >= 10 && nowEastern.Hour < 11) ||
                   (nowEastern.Hour >= 15 && nowEastern.Hour < 16);
        }


        public static bool IswithingTradingHours()
        {
            // if Weekend Return True
            if (IsWeekEnd())
                return false;

            TimeSpan timenow = TimeHelper.EstNow.TimeOfDay;
            TimeSpan OpeningTime = new TimeSpan(09, 30, 00);
            TimeSpan closingTime = new TimeSpan(16, 00, 00);

            return timenow >= OpeningTime && timenow <= closingTime;

        }

        public static bool IsForexMarketOpen()
        {
            // Market Hours ==> 5 p.m. EST on Sunday until 4 p.m. EST on Friday

            // if Saturday return False
            if (TimeHelper.EstNow.DayOfWeek == DayOfWeek.Saturday)
                return false;

            // If Sunday and less than 5pm return false
            if (TimeHelper.EstNow.DayOfWeek == DayOfWeek.Sunday &&
                TimeHelper.EstNow.TimeOfDay < new TimeSpan(17, 00, 00))
                return false;

            // if Friday and greater than 4pm return false
            if (TimeHelper.EstNow.DayOfWeek == DayOfWeek.Friday &&
                TimeHelper.EstNow.TimeOfDay > new TimeSpan(16, 00, 00))
                return false;

            return true;
        }

        /// <summary>
        /// Between 8 a.m. to 4:00 p.m. EST
        /// </summary>
        /// <returns></returns>
        public static bool IsBetweenEightAmAndFourPmEst()
        {
            if (IsWeekEnd())
                return false;

            // 4 a.m. to 9:30 a.m. EST
            TimeSpan timenow = TimeHelper.EstNow.TimeOfDay;
            TimeSpan EightAmOpeningTime = new TimeSpan(08, 00, 00);
            TimeSpan MktClosingTime = new TimeSpan(16, 00, 00);

            return timenow >= EightAmOpeningTime && timenow < MktClosingTime;
        }

        /// <summary>
        /// Between 7 a.m. to 3:50 p.m. EST
        /// </summary>
        /// <returns></returns>
        public static bool IsBetweenSevenAmAndThreeFiftyPmEst()
        {
            if (IsWeekEnd())
                return false;

            // 4 a.m. to 9:30 a.m. EST
            TimeSpan timenow = TimeHelper.EstNow.TimeOfDay;
            TimeSpan EightAmOpeningTime = new TimeSpan(07, 00, 00);
            TimeSpan MktClosingTime = new TimeSpan(15, 50, 00);

            return timenow >= EightAmOpeningTime && timenow < MktClosingTime;
        }

        /// <summary>
        /// Between 8 a.m. to 4:00 p.m. EST
        /// </summary>
        /// <returns></returns>
        public static bool IsBetweenSevenAmAndFourPmEst()
        {
            if (IsWeekEnd())
                return false;

            // 4 a.m. to 9:30 a.m. EST
            TimeSpan timenow = TimeHelper.EstNow.TimeOfDay;
            TimeSpan EightAmOpeningTime = new TimeSpan(07, 00, 00);
            TimeSpan MktClosingTime = new TimeSpan(16, 00, 00);

            return timenow >= EightAmOpeningTime && timenow < MktClosingTime;
        }


        /// <summary>
        /// Between 8 a.m. to 4:00 p.m. EST
        /// </summary>
        /// <returns></returns>
        public static bool IsBetweenEightAmAndEightPmEst()
        {
            if (IsWeekEnd())
                return false;

            // 4 a.m. to 9:30 a.m. EST
            TimeSpan timenow = TimeHelper.EstNow.TimeOfDay;
            TimeSpan EightAmOpeningTime = new TimeSpan(08, 00, 00);
            TimeSpan MktClosingTime = new TimeSpan(20, 00, 00);

            return timenow >= EightAmOpeningTime && timenow < MktClosingTime;
        }

        /// <summary>
        /// Between 4.10 a.m. to 8:00 p.m. EST
        /// </summary>
        /// <returns></returns>
        public static bool IsBetweenFourAmAndEightPmEst()
        {
            if (IsWeekEnd())
                return false;

            // 4 a.m. to 9:30 a.m. EST
            TimeSpan timenow = TimeHelper.EstNow.TimeOfDay;
            TimeSpan FourTenAmOpeningTime = new TimeSpan(04, 10, 00);
            TimeSpan MktClosingTime = new TimeSpan(20, 00, 00);

            return timenow >= FourTenAmOpeningTime && timenow < MktClosingTime;
        }

        public static bool IsPreMarket()
        {
            if (IsWeekEnd())
                return false;

            // 4 a.m. to 9:30 a.m. EST
            TimeSpan timenow = TimeHelper.EstNow.TimeOfDay;
            TimeSpan PreMktOpeningTime = new TimeSpan(04, 00, 00);
            TimeSpan PreMktClosingTime = new TimeSpan(09, 30, 00);

            return timenow >= PreMktOpeningTime && timenow < PreMktClosingTime;

        }

        public static bool IsAfterMarket()
        {
            if (IsWeekEnd())
                return true;

            // 4 a.m. to 9:30 a.m. EST
            TimeSpan timenow = TimeHelper.EstNow.TimeOfDay;
            TimeSpan AfterMktOpeningTime = new TimeSpan(16, 00, 00);
            TimeSpan AfterMktClosingTime = new TimeSpan(20, 00, 00);

            return timenow > AfterMktOpeningTime && timenow <= AfterMktClosingTime;

        }

        /// <summary>
        /// 9:30 AM - 11:00AM && 2:00 PM -- 3:50 PM
        /// </summary>
        public static bool IsWithinStockPowerHours()
        {
            // Convert current UTC time to U.S. Eastern Time
            TimeZoneInfo easternZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            DateTime easternNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, easternZone);

            TimeSpan currentTime = easternNow.TimeOfDay;

            // Define power trading windows
            TimeSpan openingStart = new TimeSpan(9, 37, 0);  // 9:30 AM
            TimeSpan openingEnd = new TimeSpan(11, 0, 0);  // 11:00 AM

            TimeSpan afternoonStart = new TimeSpan(14, 0, 0); // 2:00 PM
            TimeSpan marketClose = new TimeSpan(15, 50, 0); // 3:50 PM

            // Return true if current time is in either power window
            return (currentTime >= openingStart && currentTime <= openingEnd) ||
                   (currentTime >= afternoonStart && currentTime <= marketClose);
        }

        public static DateTime GetUsMarketCloseUtc(DateTime currentUtcTime)
        {
            // U.S. Eastern Time zone (handles both EST and EDT based on date)
            TimeZoneInfo easternZone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

            // Convert current UTC time to Eastern Time
            DateTime easternNow = TimeZoneInfo.ConvertTimeFromUtc(currentUtcTime, easternZone);

            // Get today's market close time in Eastern Time (4:00 PM ET)
            DateTime marketCloseEastern = easternNow.Date.AddHours(16); // 4:00 PM ET

            // Convert that market close time back to UTC
            DateTime marketCloseUtc = TimeZoneInfo.ConvertTimeToUtc(marketCloseEastern, easternZone);

            return marketCloseUtc;
        }
    }

}
