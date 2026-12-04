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

            var values = new object[15];
            for (int i = 0; i < 10; i++) values[i] = sourceRow[i];
            values[10] = student.SanctionPeriodHeldModuleCount.Value;
            values[11] = student.SanctionPeriodAbsenceModuleCount.Value;
            values[12] = student.SanctionYearModuleCount.Value;
            values[13] = student.LastSanctionAbsencePercentage;
            values[14] = student.LastSanctionAbsencePercentage.ToString("0.00", CultureInfo.GetCultureInfo("da-DK"));
            return values;
        }

        private static string IdentityKey(string cpr, string className) => JsonConvert.SerializeObject(new[] { cpr, className });
    }
}
