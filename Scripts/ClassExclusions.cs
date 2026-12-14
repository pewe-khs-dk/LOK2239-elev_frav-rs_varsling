using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;

namespace LOK2239
{
    // Classes listed in 'Fremmøde - hold der udelades.xlsx' are left out of all processing while today is within
    // their period (Første dato to Sidste dato, both inclusive). Load once per run before processing students.
    public static class ClassExclusions
    {
        public const string FileName = "Fremmøde - hold der udelades.xlsx";
        private static readonly HashSet<string> excluded = new(StringComparer.OrdinalIgnoreCase);

        // Every period in the list, in list order, and whether today is inside it. Used for the SME mail.
        public static List<(string ClassName, DateTime First, DateTime Last, bool Active)> Periods { get; } = new();

        public static string FilePath() => Path.Combine(Config.Values.LetterFolder, FileName);

        // Returns one Danish SME message per class excluded today.
        public static List<string> Load(DataTable list, DateTime today)
        {
            foreach (string column in new[] { "Første dato", "Sidste dato", "Holdnavn" })
                if (!list.Columns.Contains(column)) throw new InvalidOperationException($"{FileName} has no column '{column}'.");

            excluded.Clear();
            Periods.Clear();
            var messages = new List<string>();
            foreach (DataRow row in list.Rows)
            {
                string className = Normalize(Convert.ToString(row["Holdnavn"]));
                if (className.Length == 0) continue;
                DateTime first = ReadDate(row["Første dato"], className), last = ReadDate(row["Sidste dato"], className);
                bool active = today.Date >= first && today.Date <= last;
                Periods.Add((className, first, last, active));
                if (!active || !excluded.Add(className)) continue;
                messages.Add($"Holdet {className} medtages ikke, da det er udelukket i perioden {first:dd-MM-yyyy} til {last:dd-MM-yyyy}.");
            }
            return messages;
        }

        public static bool IsExcluded(string className) => excluded.Contains(Normalize(className));

        // Rows of the absence extract whose class (Holdårsnavn) is not excluded.
        public static DataTable WithoutExcludedClasses(DataTable extract)
        {
            DataTable kept = extract.Clone();
            foreach (DataRow row in extract.Rows)
                if (!IsExcluded(ExtractColumns.Text(row, ExtractColumns.ClassName))) kept.ImportRow(row);
            return kept;
        }

        private static string Normalize(string name) =>
            string.Join(" ", (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));

        private static DateTime ReadDate(object value, string className) => value switch
        {
            DateTime date => date.Date,
            double serial => DateTime.FromOADate(serial).Date,
            string text when DateTime.TryParse(text.Trim(), CultureInfo.GetCultureInfo("da-DK"), DateTimeStyles.None, out DateTime parsed) => parsed.Date,
            _ => throw new FormatException($"{FileName}: invalid date '{value}' for class '{className}'."),
        };
    }
}
