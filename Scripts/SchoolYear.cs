using System;

namespace LOK2239
{
    // School year boundaries. All data (students, letters, logs) is kept per school year, in a folder like "2026-2027".
    public static class SchoolYear
    {
        // New school-year folder from this date: a fresh start, every student is checked for a first violation again.
        public const int SwitchMonth = 7, SwitchDay = 15;

        // No run in the summer break (the job is not scheduled then either). The folder switch (15 July) lies inside it, so
        // the first run of a new year comes after the break. Without it, Lectio might still report last year's absence
        // after the switch and letter 1 would go again to every student over 25 % last year. Rather no letters than too many.
        public const int SummerBreakStartMonth = 6, SummerBreakStartDay = 1;
        public const int SummerBreakEndMonth = 8, SummerBreakEndDay = 9;

        private static readonly System.Globalization.CultureInfo Danish = System.Globalization.CultureInfo.GetCultureInfo("da-DK");

        // "2026-2027" for any date from 15 July 2026 up to 14 July 2027.
        public static string FolderName(DateTime today)
        {
            int startYear = today.Date >= new DateTime(today.Year, SwitchMonth, SwitchDay) ? today.Year : today.Year - 1;
            return $"{startYear}-{startYear + 1}";
        }

        public static bool IsSummerBreak(DateTime today) =>
            today.Date >= new DateTime(today.Year, SummerBreakStartMonth, SummerBreakStartDay) &&
            today.Date <= new DateTime(today.Year, SummerBreakEndMonth, SummerBreakEndDay);

        public static string SummerBreakText =>
            $"Sommerferie: ingen kørsel mellem {SummerBreakStartDay}. {Danish.DateTimeFormat.GetMonthName(SummerBreakStartMonth)} " +
            $"og {SummerBreakEndDay}. {Danish.DateTimeFormat.GetMonthName(SummerBreakEndMonth)}. " +
            "Der er ikke hentet fravær fra Lectio, og der er ikke sendt breve.";
    }
}
