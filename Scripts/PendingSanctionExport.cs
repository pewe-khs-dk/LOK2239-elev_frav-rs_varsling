using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using Newtonsoft.Json;
using C = LOK2239.ExtractColumns;

namespace LOK2239
{
    // Data shaping only: workflows own enumeration, state routing, errors and Excel/file operations.
    // All columns are addressed by name.
    public static class PendingSanctionExport
    {
        // Merge fields with dates, written as Danish text so Word mail merge shows them exactly like this.
        public const string PeriodStart = "Periode start";     // "7. september 2026", empty for Letter 1
        public const string LetterDate = "Brevdato";            // "04-12-2026"
        public const string CountDate = "Opgørelsesdato";       // "4. december 2026"

        public static Dictionary<string, DataTable> CreateTables(DataTable source)
        {
            string missing = source == null ? "all" : C.MissingColumns(source);
            if (missing.Length > 0) throw new InvalidOperationException($"The enriched extract is missing columns: {missing}");

            var tables = new Dictionary<string, DataTable>(StringComparer.Ordinal);
            foreach (string state in new[] { nameof(StudentState.Letter1Pending), nameof(StudentState.Letter2Pending),
                nameof(StudentState.Letter3Pending), nameof(StudentState.StudievejlederMailPending) })
            {
                var table = new DataTable(state);
                foreach (string name in C.Source) table.Columns.Add(name, source.Columns[name].DataType);
                foreach (string name in new[] { C.HeldModules, C.AbsenceModules, C.YearModules, C.Percentage }) table.Columns.Add(name, typeof(decimal));
                table.Columns.Add(C.PercentageText, typeof(string));
                table.Columns.Add(PeriodStart, typeof(string));
                table.Columns.Add(LetterDate, typeof(string));
                table.Columns.Add(CountDate, typeof(string));
                table.Columns.Add(C.StudentId, typeof(string));
                tables.Add(state, table);
            }
            return tables;
        }

        public static Dictionary<string, DataRow> BuildSourceIndex(DataTable source)
        {
            var index = new Dictionary<string, DataRow>(StringComparer.Ordinal);
            foreach (DataRow row in source.Rows)
            {
                string cpr = Convert.ToString(row[C.Cpr]);
                string className = Convert.ToString(row[C.ClassName]);
                if (string.IsNullOrWhiteSpace(cpr) && string.IsNullOrWhiteSpace(className)) continue;
                string key = IdentityKey(cpr, className);
                if (!index.TryAdd(key, row)) index[key] = null; // A duplicate must never choose an arbitrary source row.
            }
            return index;
        }

        // Values for one row of a pending table (in the table's column order, filled by column name).
        public static object[] GetRowValues(DataTable table, ClassStudent student, Dictionary<string, DataRow> sourceIndex)
        {
            if (!student.SanctionPeriodHeldModuleCount.HasValue || !student.SanctionPeriodAbsenceModuleCount.HasValue
                || !student.SanctionYearModuleCount.HasValue)
                throw new InvalidOperationException("Pending student has no complete sanction-period export snapshot. Manual backfill is required.");
            if (!sourceIndex.TryGetValue(IdentityKey(student.StudentCpr, student.ClassName), out DataRow sourceRow))
                throw new InvalidOperationException("Pending student has no matching CPR and class in the enriched extract.");
            if (sourceRow == null)
                throw new InvalidOperationException("Pending student has multiple matching CPR and class rows in the enriched extract.");

            var danish = CultureInfo.GetCultureInfo("da-DK");
            DataRow row = table.NewRow();
            foreach (string name in C.Source) row[name] = sourceRow[name];
            // Minutes show the sanction period (not year-to-date) so they match the module columns and the percentage.
            // For Letter 1 the period is the whole year.
            row[C.HeldMinutes] = PeriodMinutes(student.SanctionPeriodHeldModuleCount.Value, table.Columns[C.HeldMinutes].DataType);
            row[C.AbsenceMinutes] = PeriodMinutes(student.SanctionPeriodAbsenceModuleCount.Value, table.Columns[C.AbsenceMinutes].DataType);
            row[C.HeldModules] = student.SanctionPeriodHeldModuleCount.Value;
            row[C.AbsenceModules] = student.SanctionPeriodAbsenceModuleCount.Value;
            row[C.YearModules] = student.SanctionYearModuleCount.Value;
            row[C.Percentage] = student.LastSanctionAbsencePercentage;
            row[C.PercentageText] = student.LastSanctionAbsencePercentage.ToString("0.00", danish);
            row[PeriodStart] = student.SanctionPeriodStartDate?.ToString("d. MMMM yyyy", danish) ?? "";
            row[LetterDate] = DateTime.Today.ToString("dd-MM-yyyy", danish);
            // The date the numbers were counted (the sanction date), also when a letter is re-sent on a later run.
            row[CountDate] = (student.LastSanctionDate ?? DateOnly.FromDateTime(DateTime.Today)).ToString("d. MMMM yyyy", danish);
            row[C.StudentId] = C.StudentIdOf(sourceRow) ?? student.StudentId ?? "";
            return row.ItemArray;
        }

        // Modules are minutes / 90, so minutes are restored by multiplying back and rounding.
        private static object PeriodMinutes(decimal modules, Type columnType)
        {
            decimal minutes = Math.Round(modules * 90m, 0, MidpointRounding.AwayFromZero);
            return columnType == typeof(object) || columnType == typeof(string)
                ? minutes : Convert.ChangeType(minutes, columnType, CultureInfo.InvariantCulture);
        }

        private static string IdentityKey(string cpr, string className) => JsonConvert.SerializeObject(new[] { cpr, className });
    }
}
