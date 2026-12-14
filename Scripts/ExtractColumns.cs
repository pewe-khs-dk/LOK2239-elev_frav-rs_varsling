using System;
using System.Data;
using System.Linq;

namespace LOK2239
{
    // The Lectio extract is read by column name and rewritten in a fixed order, so the rest of the process can keep
    // using positions: A-J source columns, K-O calculated columns (formulas), P Elev (LectioID).
    // New or moved columns in the Lectio report therefore do not break the position-based code.
    public static class ExtractColumns
    {
        public const string StudentId = "Elev (LectioID)";

        // Columns A-J, in this order.
        public static readonly string[] Source =
        {
            "Navn", "CPR-nummer (med bindestreg)", "Stamklasse", "Udmeldt pr.",
            "Værge1 Cpr (med bindestreg) (cpr-register)", "Værge2 Cpr (med bindestreg) (cpr-register)",
            "Holdårsnavn", "Elevminutter", "Elevfraværminutter", "Holdnorm (minutter)",
        };

        // Columns K-O, filled with formulas by AddFullExtractPercentages.
        public static readonly string[] Calculated =
            { "Moduler der er afviklet", "Fraværs-moduler", "Moduler for året", "Procent", "Fravær flet" };

        // Extract as read from Lectio (any column order) -> A-J source, K-O empty, P Elev (LectioID).
        public static DataTable Normalize(DataTable extract)
        {
            DataColumn Find(string name) =>
                extract.Columns.Cast<DataColumn>().FirstOrDefault(c => string.Equals(c.ColumnName.Trim(), name, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"The absence extract has no column '{name}'. Check the report template in Lectio.");

            DataColumn[] sourceColumns = Source.Select(Find).Append(Find(StudentId)).ToArray();
            var normalized = new DataTable(extract.TableName);
            foreach (string name in Source) normalized.Columns.Add(name, sourceColumns[Array.IndexOf(Source, name)].DataType);
            foreach (string name in Calculated) normalized.Columns.Add(name, typeof(string));
            normalized.Columns.Add(StudentId, sourceColumns[^1].DataType);

            foreach (DataRow row in extract.Rows)
            {
                var values = new object[normalized.Columns.Count];
                for (int i = 0; i < Source.Length; i++) values[i] = row[sourceColumns[i]];
                for (int i = Source.Length; i < Source.Length + Calculated.Length; i++) values[i] = DBNull.Value;
                values[^1] = row[sourceColumns[^1]];
                normalized.Rows.Add(values);
            }
            return normalized;
        }

        // Everything the original sheet may contain (header row included), so it can be cleared before the rewrite.
        public static string ClearRange(DataTable original) =>
            $"A1:{ColumnLetter(Math.Max(original.Columns.Count, Source.Length + Calculated.Length + 1))}{original.Rows.Count + 1}";

        // Elev (LectioID) of an extract row, trimmed; null when the column is missing or empty.
        public static string StudentIdOf(DataRow row)
        {
            if (!row.Table.Columns.Contains(StudentId)) return null;
            string id = Convert.ToString(row[StudentId])?.Trim();
            return string.IsNullOrEmpty(id) ? null : id;
        }

        private static string ColumnLetter(int columnNumber)
        {
            string letters = "";
            for (; columnNumber > 0; columnNumber = (columnNumber - 1) / 26)
                letters = (char)('A' + (columnNumber - 1) % 26) + letters;
            return letters;
        }
    }
}
