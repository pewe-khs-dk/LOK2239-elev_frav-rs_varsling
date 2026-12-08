using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net;
using System.Text;

namespace LOK2239
{
    // Collects what the system owner (EmailAddressSME) must know about a run and builds the HTML mail body.
    public static class SmeReport
    {
        private static readonly List<string> excludedStudents = new();

        // Column A of a pending workbook is the student name (Navn).
        public static void AddExcludedStudent(DataRow pendingRow)
        {
            string name = Convert.ToString(pendingRow[0])?.Trim() ?? "";
            if (name.Length > 0 && !excludedStudents.Contains(name, StringComparer.OrdinalIgnoreCase)) excludedStudents.Add(name);
        }

        public static string BuildHtml()
        {
            var html = new StringBuilder();
            html.Append("Hold der udelades:<br>");
            AppendLines(html, ClassExclusions.ExcludedPeriods.Select(c => $"{c.ClassName}, periode {c.First:dd-MM-yyyy} til {c.Last:dd-MM-yyyy}"));
            html.Append("<br>Elever der udelades:<br>");
            AppendLines(html, excludedStudents);
            return html.ToString();
        }

        private static void AppendLines(StringBuilder html, IEnumerable<string> lines)
        {
            bool any = false;
            foreach (string line in lines) { html.Append(WebUtility.HtmlEncode(line)).Append("<br>"); any = true; }
            if (!any) html.Append("(ingen)<br>");
        }
    }
}
