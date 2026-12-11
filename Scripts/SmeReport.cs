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
        private const string CellStyle = "border:1px solid #c8c8c8;padding:6px 10px;vertical-align:top;text-align:left";
        private static readonly StudentState[] LetterColumns =
            { StudentState.Letter1Sent, StudentState.Letter2Sent, StudentState.Letter3Sent, StudentState.StudievejlederMailSent };

        private static readonly List<string> excludedStudents = new();
        private static readonly List<(string Name, string ClassName, List<StudentAction> Letters)> sentLetters = new();

        // Column A of a pending workbook is the student name (Navn).
        public static void AddExcludedStudent(DataRow pendingRow)
        {
            string name = Convert.ToString(pendingRow[0])?.Trim() ?? "";
            if (name.Length > 0 && !excludedStudents.Contains(name, StringComparer.OrdinalIgnoreCase)) excludedStudents.Add(name);
        }

        // Call after a class/student has changed to a sent state this run.
        public static void AddStateChange(ClassStudent student) =>
            sentLetters.Add((student.StudentName?.Trim(), student.ClassName, StudentActionText.SentActions(student)));

        public static string BuildHtml()
        {
            var html = new StringBuilder("<div style=\"font-family:Calibri,Arial,sans-serif;font-size:11pt;color:#222\">");

            Heading(html, "Hold der udelades");
            // All periods from the list; active ones (today inside the period) are marked and excluded from processing.
            DateTime today = DateTime.Today;
            Bullets(html, ClassExclusions.Periods
                .OrderBy(c => c.ClassName, StringComparer.CurrentCultureIgnoreCase).ThenBy(c => c.First)
                .Select(c => c.Active
                    ? $"<b>{Encode(c.ClassName)}</b>, periode <b>{c.First:dd-MM-yyyy}</b> til <b>{c.Last:dd-MM-yyyy}</b> (slutter om {(c.Last - today).Days} dage)"
                    : $"<span style=\"color:#888\">" +
                      (c.First > today ? $"(bliver aktiv om {(c.First - today).Days} dage)" : $"(sluttede for {(today - c.Last).Days} dage siden)") +
                      $" {Encode(c.ClassName)}, periode {c.First:dd-MM-yyyy} til {c.Last:dd-MM-yyyy}</span>")
                .ToList());

            Heading(html, "Elever der udelades");
            Bullets(html, excludedStudents.Select(Encode).ToList());

            Heading(html, "Afsendte breve");
            if (sentLetters.Count == 0) html.Append("<p style=\"margin:0\"><i>(ingen)</i></p>");
            else SentLettersTable(html);

            Heading(html, "Ikke afsendte breve");
            Bullets(html, notSent.GroupBy(entry => (entry.PendingState, entry.Reason)).Select(group =>
                $"<b>{Encode(PendingLetterName(group.Key.PendingState))}</b>: {group.Count()} elev(er) ({Encode(group.Key.Reason)}): " +
                string.Join(", ", group.Select(entry => Encode(entry.Student)))).ToList());

            return html.Append("</div>").ToString();
        }

        // Letters that stay pending after this run (IMS print failed, no letter template, ...). They are retried next run.
        private static readonly List<(string PendingState, string Reason, string Student)> notSent = new();

        // Columns A (name) and G (class) of a pending workbook row.
        public static void AddNotSent(string pendingState, DataRow[] rows, string reason)
        {
            foreach (DataRow row in rows)
                notSent.Add((pendingState, reason, $"{Convert.ToString(row[0])?.Trim()} ({Convert.ToString(row[6])?.Trim()})"));
        }

        private static string PendingLetterName(string pendingState) =>
            Enum.TryParse(pendingState, out StudentState state)
                ? StudentActionText.LetterName(PendingSanctionDelivery.SentState(state)) ?? pendingState
                : pendingState;

        private static void SentLettersTable(StringBuilder html)
        {
            html.Append("<table style=\"border-collapse:collapse\"><tr style=\"background:#e8eef7\">");
            foreach (string header in new[] { "Navn", "Klasse", "Brev 1", "Brev 2", "Brev 3", "Studievejleder" })
                html.Append($"<th style=\"{CellStyle}\">{header}</th>");
            html.Append("</tr>");

            foreach (var (name, className, letters) in sentLetters)
            {
                StudentAction latest = letters.LastOrDefault();
                html.Append($"<tr><td style=\"{CellStyle}\"><b>{Encode(name)}</b></td><td style=\"{CellStyle}\">{Encode(className)}</td>");
                foreach (StudentState column in LetterColumns)
                {
                    StudentAction letter = letters.LastOrDefault(action => action.State == column);
                    html.Append($"<td style=\"{CellStyle}\">{(letter == null ? "" : LetterCell(letter, ReferenceEquals(letter, latest)))}</td>");
                }
                html.Append("</tr>");
            }
            html.Append("</table>");
        }

        // Earlier letters are grey; the letter handled in this run is shown in normal colour.
        private static string LetterCell(StudentAction letter, bool isLatest)
        {
            string status = letter.Type == StudentActionType.LetterExcluded
                ? "<span style=\"color:#b35900\"><b>Udeladt</b></span> (udeladelsesliste)"
                : isLatest ? "<span style=\"color:#2e7d32\"><b>Afsendt</b></span>" : "<b>Afsendt</b>";
            return $"<div style=\"color:{(isLatest ? "#222" : "#888")}\">{status} {StudentActionText.Date(letter)}<br>" +
                   $"Fravær: {Encode(StudentActionText.Percentage(letter))}<br>" +
                   $"Moduler: {Encode(StudentActionText.Modules(letter))}<br>" +
                   $"Periode: {Encode(StudentActionText.Period(letter))}</div>";
        }

        private static void Heading(StringBuilder html, string text) =>
            html.Append($"<h3 style=\"margin:16px 0 4px 0;font-size:13pt;color:#1f3864\">{text}</h3>");

        // A bulleted list of already-encoded HTML items, or (ingen) when empty.
        private static void Bullets(StringBuilder html, List<string> items)
        {
            if (items.Count == 0) { html.Append("<p style=\"margin:0\"><i>(ingen)</i></p>"); return; }
            html.Append("<ul style=\"margin:0;padding-left:20px\">");
            foreach (string item in items) html.Append("<li>").Append(item).Append("</li>");
            html.Append("</ul>");
        }

        private static string Encode(string text) => WebUtility.HtmlEncode(text ?? "");
    }
}
