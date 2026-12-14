using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;

namespace LOK2239
{
    // Column names of the Lectio absence extract and of the tables built from it (enriched extract, pending workbooks,
    // merge data). All code reads columns by these names, never by position, so Lectio may add or move columns.
    public static class ExtractColumns
    {
        // From Lectio.
        public const string Name = "Navn";
        public const string Cpr = "CPR-nummer (med bindestreg)";
        public const string ClassName = "Holdårsnavn";
        public const string HeldMinutes = "Elevminutter";
        public const string AbsenceMinutes = "Elevfraværminutter";
        public const string YearMinutes = "Holdnorm (minutter)";
        public const string StudentId = "Elev (LectioID)";

        // Calculated by the robot (minutes / 90 = modules).
        public const string HeldModules = "Moduler der er afviklet";
        public const string AbsenceModules = "Fraværs-moduler";
        public const string YearModules = "Moduler for året";
        public const string Percentage = "Procent";
        public const string PercentageText = "Fravær flet"; // Percentage as Danish text ("27,50") for Word merge.

        // Lectio columns kept in the enriched extract and the pending workbooks, in this order.
        public static readonly string[] Source =
        {
            Name, Cpr, "Stamklasse", "Udmeldt pr.",
            "Værge1 Cpr (med bindestreg) (cpr-register)", "Værge2 Cpr (med bindestreg) (cpr-register)",
            ClassName, HeldMinutes, AbsenceMinutes, YearMinutes,
        };

        public static readonly string[] Calculated = { HeldModules, AbsenceModules, YearModules, Percentage, PercentageText };

        private const decimal MinutesPerModule = 90m;

        // Lectio extract (any column order, extra columns ignored) -> Lectio columns, Elev (LectioID), calculated columns.
        // Rows where Elevminutter or Elevfraværminutter is zero or empty are left out (nothing to check).
        public static DataTable Enrich(DataTable extract)
        {
            DataColumn Find(string name) =>
                extract.Columns.Cast<DataColumn>().FirstOrDefault(c => string.Equals(c.ColumnName.Trim(), name, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"The absence extract has no column '{name}'. Check the report template in Lectio.");

            var sourceColumns = Source.Append(StudentId).ToDictionary(name => name, Find);
            var enriched = new DataTable(extract.TableName);
            foreach (var (name, column) in sourceColumns) enriched.Columns.Add(name, column.DataType);
            foreach (string name in new[] { HeldModules, AbsenceModules, YearModules, Percentage }) enriched.Columns.Add(name, typeof(decimal));
            enriched.Columns.Add(PercentageText, typeof(string));

            var danish = CultureInfo.GetCultureInfo("da-DK");
            foreach (DataRow row in extract.Rows)
            {
                decimal? held = OptionalNumber(row[sourceColumns[HeldMinutes]]);
                decimal? absence = OptionalNumber(row[sourceColumns[AbsenceMinutes]]);
                if (!held.HasValue || !absence.HasValue || held == 0m || absence == 0m) continue;

                DataRow target = enriched.NewRow();
                foreach (var (name, column) in sourceColumns) target[name] = row[column];
                decimal percentage = absence.Value / held.Value * 100m;
                target[HeldModules] = held.Value / MinutesPerModule;
                target[AbsenceModules] = absence.Value / MinutesPerModule;
                target[YearModules] = (OptionalNumber(row[sourceColumns[YearMinutes]]) ?? 0m) / MinutesPerModule;
                target[Percentage] = percentage;
                target[PercentageText] = percentage.ToString("0.00", danish);
                enriched.Rows.Add(target);
            }
            return enriched;
        }

        // Required columns missing from an enriched extract read back from Excel; empty when all are there.
        public static string MissingColumns(DataTable enriched) =>
            string.Join(", ", Source.Concat(Calculated).Append(StudentId).Where(name => !enriched.Columns.Contains(name)));

        // Everything the original sheet may contain (header row included), so it can be cleared before the rewrite.
        public static string ClearRange(DataTable original) =>
            $"A1:{ColumnLetter(Math.Max(original.Columns.Count, Source.Length + Calculated.Length + 1))}{original.Rows.Count + 1}";

        // Trimmed text of a column; empty string when missing.
        public static string Text(DataRow row, string column) => Convert.ToString(row[column])?.Trim() ?? "";

        // Elev (LectioID) of a row, trimmed; null when the column is missing or empty.
        public static string StudentIdOf(DataRow row)
        {
            if (!row.Table.Columns.Contains(StudentId)) return null;
            string id = Text(row, StudentId);
            return id.Length == 0 ? null : id;
        }

        private static decimal? OptionalNumber(object value) =>
            value == null || value == DBNull.Value || (value is string text && text.Trim().Length == 0)
                ? null : StudentPersistence.ReadNumber(value);

        private static string ColumnLetter(int columnNumber)
        {
            string letters = "";
            for (; columnNumber > 0; columnNumber = (columnNumber - 1) / 26)
                letters = (char)('A' + (columnNumber - 1) % 26) + letters;
            return letters;
        }
    }
}
