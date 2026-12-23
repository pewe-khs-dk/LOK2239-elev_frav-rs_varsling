using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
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

        private static readonly List<string> excludedStudents = new();   // Listed students whose letter was held back this run.
        private static List<string> exclusionListNames = new();          // All names in the student exclusion list, as written there.

        public static void SetExclusionListNames(IEnumerable<string> names) =>
            exclusionListNames = names.Select(name => name.Trim()).Where(name => name.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList();
        private static readonly List<(string Name, string ClassName, List<StudentAction> Letters)> sentLetters = new();

        // Navn column of a pending workbook row.
        public static void AddExcludedStudent(DataRow pendingRow)
        {
            string name = ExtractColumns.Text(pendingRow, ExtractColumns.Name);
            if (name.Length > 0 && !excludedStudents.Contains(name, StringComparer.OrdinalIgnoreCase)) excludedStudents.Add(name);
        }

        // Call after a class/student has changed to a sent state this run.
        public static void AddStateChange(ClassStudent student) =>
            sentLetters.Add((student.StudentName?.Trim(), student.ClassName, StudentActionText.SentActions(student)));

        // Set when the run reused the report already in the Downloads folder instead of downloading it (debug switch).
        private static DateTime? reusedReportTime;

        public static void SetReusedReport(string filePath) => reusedReportTime = File.GetLastWriteTime(filePath);

        public static string BuildHtml()
        {
            var html = new StringBuilder("<div style=\"font-family:Calibri,Arial,sans-serif;font-size:11pt;color:#222\">");
            if (reusedReportTime is DateTime reused)
                html.Append("<p style=\"margin:0 0 8px 0;color:#b35900\"><b>OBS: Rapporten er ikke hentet fra Lectio i denne kørsel. " +
                            $"Genbrugt fil fra Overførsler (gemt {reused:dd-MM-yyyy HH:mm}).</b></p>");
            if (SchoolYear.IsSummerBreak(DateTime.Today))
                html.Append($"<p style=\"margin:0 0 8px 0\"><b>{Encode(SchoolYear.SummerBreakText)}</b></p>");
            else if (ExecutionMode.IsPreview)
                html.Append($"<p style=\"margin:0 0 8px 0\">De flettede breve til kontrol kan findes i '<b>{Encode(PendingSanctionDelivery.GeneratedLettersDisplayPath())}</b></br>'.");
            else
                html.Append("<p style=\"margin:0 0 8px 0\">Breve til afsendelse er klar. <b style=\"color:#b35900\">Elev noter er tilføjet automatisk.</b></p>" +
                            $"<p style=\"margin:0 0 8px 0\">De flettede breve kan findes i '<b>{Encode(PendingSanctionDelivery.GeneratedLettersDisplayPath())}</b>' " +
                            "og skal manuelt afsendes med IMS. <b style=\"color:#b35900\">Ingen breve er automatisk afsendt.</b></p>");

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
                .ToList(), MissingFileText(ClassExclusions.FilePath()));

            Heading(html, "Elever der udelades");
            // Everyone on the list; students whose letter was actually held back in this run are marked.
            string heldBack = ExecutionMode.IsPreview ? "brev ville blive udeladt i denne kørsel" : "brev udeladt i denne kørsel";
            Bullets(html, exclusionListNames
                .Select(name => excludedStudents.Any(skipped => SameName(skipped, name))
                    ? $"<b>{Encode(name)}</b> <span style=\"color:#b35900\">({heldBack})</span>"
                    : Encode(name))
                .ToList(), MissingFileText(PendingSanctionDelivery.ExclusionListPath()));

            // Preview sends nothing: the letters of this run would be sent in a Full run.
            Heading(html, ExecutionMode.IsPreview ? "Elever der ville modtage brev" : "Elever med breve til afsendelse");
            if (sentLetters.Count == 0) html.Append("<p style=\"margin:0\"><i>(ingen)</i></p>");
            else SentLettersTable(html);

            // Only shown when letters failed (e.g. IMS print error, missing letter template): one section per reason.
            foreach (var group in notSent.GroupBy(entry => entry.Reason))
            {
                Heading(html, $"Ikke afsendte breve, årsag: {Encode(group.Key)}");
                Table(html, new[] { "Navn", "Klasse", "Brev" }, group
                    .OrderBy(entry => entry.PendingState).ThenBy(entry => entry.ClassName).ThenBy(entry => entry.Name)
                    .Select(entry => new[] { $"<b>{Encode(entry.Name)}</b>", Encode(entry.ClassName), Encode(PendingLetterName(entry.PendingState)) }));
            }

            return html.Append("</div>").ToString();
        }

        // Letters that stay pending after this run (IMS print failed, no letter template, ...). They are retried next run.
        private static readonly List<(string PendingState, string Reason, string Name, string ClassName)> notSent = new();

        // Navn and Holdårsnavn of a pending workbook row.
        public static void AddNotSent(string pendingState, DataRow[] rows, string reason)
        {
            foreach (DataRow row in rows)
                notSent.Add((pendingState, reason, ExtractColumns.Text(row, ExtractColumns.Name), ExtractColumns.Text(row, ExtractColumns.ClassName)));
        }

        // A simple bordered table; cells are already-encoded HTML.
        private static void Table(StringBuilder html, string[] headers, IEnumerable<string[]> rows)
        {
            html.Append("<table style=\"border-collapse:collapse\"><tr style=\"background:#e8eef7\">");
            foreach (string header in headers) html.Append($"<th style=\"{CellStyle}\">{header}</th>");
            html.Append("</tr>");
            foreach (string[] cells in rows)
            {
                html.Append("<tr>");
                foreach (string cell in cells) html.Append($"<td style=\"{CellStyle}\">{cell}</td>");
                html.Append("</tr>");
            }
            html.Append("</table>");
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
                : !isLatest ? "<b>Afsendt</b>" // Earlier letters were really sent.
                : ExecutionMode.IsPreview ? "<span style=\"color:#b35900\"><b>Preview</b></span>"
                : "<span style=\"color:#2e7d32\"><b>Klar til afsendelse</b></span>";
            return $"<div style=\"color:{(isLatest ? "#222" : "#888")}\">{status} {StudentActionText.Date(letter)}<br>" +
                   $"Fravær: {Encode(StudentActionText.Percentage(letter))}<br>" +
                   $"Moduler: {Encode(StudentActionText.Modules(letter))}<br>" +
                   $"Periode: {Encode(StudentActionText.Period(letter))}</div>";
        }

        private static void Heading(StringBuilder html, string text) =>
            html.Append($"<h3 style=\"margin:16px 0 4px 0;font-size:13pt;color:#1f3864\">{text}</h3>");

        // "(ingen, filen '...' blev ikke fundet)" when an optional list file is missing, else plain "(ingen)".
        private static string MissingFileText(string path) =>
            File.Exists(path) ? "(ingen)" : $"(ingen, filen '{Encode(Path.GetFileName(path))}' blev ikke fundet)";

        // A bulleted list of already-encoded HTML items, or the empty text (default "(ingen)").
        private static void Bullets(StringBuilder html, List<string> items, string emptyText = "(ingen)")
        {
            if (items.Count == 0) { html.Append($"<p style=\"margin:0\"><i>{emptyText}</i></p>"); return; }
            html.Append("<ul style=\"margin:0;padding-left:20px\">");
            foreach (string item in items) html.Append("<li>").Append(item).Append("</li>");
            html.Append("</ul>");
        }

        private static string Encode(string text) => WebUtility.HtmlEncode(text ?? "");

        // Same rule as the exclusion list match: case-insensitive, extra spaces ignored.
        private static bool SameName(string a, string b) =>
            string.Equals(string.Join(" ", (a ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)),
                          string.Join(" ", (b ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)), StringComparison.OrdinalIgnoreCase);
    }
}
