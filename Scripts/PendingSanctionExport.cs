using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using Newtonsoft.Json;

namespace LOK2239
{
    // Data shaping only: workflows own enumeration, state routing, errors and Excel/file operations.
    public static class PendingSanctionExport
    {
        public static Dictionary<string, DataTable> CreateTables(DataTable source)
        {
            if (source == null || source.Columns.Count < 15)
                throw new InvalidOperationException("The enriched extract must contain columns A:O.");
            var tables = new Dictionary<string, DataTable>(StringComparer.Ordinal);
            foreach (string state in new[] { nameof(StudentState.Letter1Pending), nameof(StudentState.Letter2Pending),
                nameof(StudentState.Letter3Pending), nameof(StudentState.StudievejlederMailPending) })
            {
                var table = new DataTable(state);
                for (int i = 0; i < 10; i++) table.Columns.Add(source.Columns[i].ColumnName, source.Columns[i].DataType);
                table.Columns.Add("Moduler der er afviklet", typeof(decimal));
                table.Columns.Add("Fraværs-moduler", typeof(decimal));
                table.Columns.Add("Moduler for året", typeof(decimal));
                table.Columns.Add("Procent", typeof(decimal));
                table.Columns.Add("Fravær flet", typeof(string));
                // Dates are written as Danish text so Word mail merge shows them exactly like this.
                table.Columns.Add("Periode start", typeof(string)); // "7. september 2026", empty for Letter 1
                table.Columns.Add("Brevdato", typeof(string));       // "04-12-2026"
                table.Columns.Add("Opgørelsesdato", typeof(string)); // "4. december 2026"
                table.Columns.Add(ExtractColumns.StudentId, typeof(string)); // Lectio Elev (LectioID) (column S)
                tables.Add(state, table);
            }
            return tables;
        }

        public static Dictionary<string, DataRow> BuildSourceIndex(DataTable source)
        {
            var index = new Dictionary<string, DataRow>(StringComparer.Ordinal);
            foreach (DataRow row in source.Rows)
            {
                string cpr = Convert.ToString(row[1]);
                string className = Convert.ToString(row[6]);
                if (string.IsNullOrWhiteSpace(cpr) && string.IsNullOrWhiteSpace(className)) continue;
                string key = IdentityKey(cpr, className);
                if (!index.TryAdd(key, row)) index[key] = null; // A duplicate must never choose an arbitrary source row.
            }
            return index;
        }

        public static object[] GetRowValues(ClassStudent student, Dictionary<string, DataRow> sourceIndex)
        {
            if (!student.SanctionPeriodHeldModuleCount.HasValue || !student.SanctionPeriodAbsenceModuleCount.HasValue
                || !student.SanctionYearModuleCount.HasValue)
                throw new InvalidOperationException("Pending student has no complete sanction-period export snapshot. Manual backfill is required.");
            if (!sourceIndex.TryGetValue(IdentityKey(student.StudentCpr, student.ClassName), out DataRow sourceRow))
                throw new InvalidOperationException("Pending student has no matching CPR and class in the enriched extract.");
            if (sourceRow == null)
                throw new InvalidOperationException("Pending student has multiple matching CPR and class rows in the enriched extract.");

            var danish = CultureInfo.GetCultureInfo("da-DK");
            var values = new object[19];
            for (int i = 0; i < 10; i++) values[i] = sourceRow[i];
            // H and I show the sanction period (not year-to-date) so they match K, L and N. For Letter 1 the period is the whole year.
            values[7] = PeriodMinutes(student.SanctionPeriodHeldModuleCount.Value, sourceRow.Table.Columns[7].DataType);
            values[8] = PeriodMinutes(student.SanctionPeriodAbsenceModuleCount.Value, sourceRow.Table.Columns[8].DataType);
            values[10] = student.SanctionPeriodHeldModuleCount.Value;
            values[11] = student.SanctionPeriodAbsenceModuleCount.Value;
            values[12] = student.SanctionYearModuleCount.Value;
            values[13] = student.LastSanctionAbsencePercentage;
            values[14] = student.LastSanctionAbsencePercentage.ToString("0.00", danish);
            values[15] = student.SanctionPeriodStartDate?.ToString("d. MMMM yyyy", danish) ?? "";
            values[16] = DateTime.Today.ToString("dd-MM-yyyy", danish);
            // The date the numbers were counted (the sanction date), also when a letter is re-sent on a later run.
            values[17] = (student.LastSanctionDate ?? DateOnly.FromDateTime(DateTime.Today)).ToString("d. MMMM yyyy", danish);
            values[18] = ExtractColumns.StudentIdOf(sourceRow) ?? student.StudentId ?? "";
            return values;
        }

        // Modules are minutes / 90 (column K/L formulas), so minutes are restored by multiplying back and rounding.
        private static object PeriodMinutes(decimal modules, Type columnType)
        {
            decimal minutes = Math.Round(modules * 90m, 0, MidpointRounding.AwayFromZero);
            return columnType == typeof(object) || columnType == typeof(string)
                ? minutes : Convert.ChangeType(minutes, columnType, CultureInfo.InvariantCulture);
        }

        private static string IdentityKey(string cpr, string className) => JsonConvert.SerializeObject(new[] { cpr, className });
    }
}
