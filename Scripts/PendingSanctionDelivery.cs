using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace LOK2239
{
    // Small helpers for delivering pending sanctions (Word merge + IMS). Workflows own the steps, logging and errors.
    public static class PendingSanctionDelivery
    {
        // IMS accepts at most 100 documents per print.
        public const int ImsBatchSize = 100;

        public static List<DataRow[]> Batches(DataTable rows, int batchSize) =>
            rows.Rows.Cast<DataRow>().Chunk(batchSize).ToList();

        public static StudentState SentState(StudentState pending) => pending switch
        {
            StudentState.Letter1Pending => StudentState.Letter1Sent,
            StudentState.Letter2Pending => StudentState.Letter2Sent,
            StudentState.Letter3Pending => StudentState.Letter3Sent,
            StudentState.StudievejlederMailPending => StudentState.StudievejlederMailSent,
            _ => throw new InvalidOperationException($"State {pending} is not a pending sanction state."),
        };

        public static string StateChangedMessage(string className, string studentName, StudentState from, StudentState to) =>
            $"[{className}] [{studentName}] State changed from {from} to {to}.";

        // Word letter template for a pending state, or null when the state has no letter (StudievejlederMailPending).
        public static string TemplatePath(string pendingState) => pendingState switch
        {
            nameof(StudentState.Letter1Pending) => Path.Combine(Config.Values.LetterFolder, Config.Values.Letter1Name),
            nameof(StudentState.Letter2Pending) => Path.Combine(Config.Values.LetterFolder, Config.Values.Letter2Name),
            nameof(StudentState.Letter3Pending) => Path.Combine(Config.Values.LetterFolder, Config.Values.Letter3Name),
            _ => null,
        };

        // Log of letters already printed to IMS this school year: "yyyy-MM-dd;<PendingState>;<hash(CPR|class)>".
        // Lets a re-run mark students as sent without printing them again (e.g. after a crash between print and save).
        public static string PrintedLogPath() => Path.Combine(Config.Values.PersistenceFolder, "PrintedLetters.log");

        public static DataRow[] PrintedRows(DataTable letters, string pendingState)
        {
            HashSet<string> printed = PrintedKeys();
            return letters.Rows.Cast<DataRow>().Where(row => printed.Contains(PrintedKey(row, pendingState))).ToArray();
        }

        public static DataTable NotYetPrinted(DataTable letters, string pendingState)
        {
            HashSet<string> printed = PrintedKeys();
            DataTable remaining = letters.Clone();
            foreach (DataRow row in letters.Rows)
                if (!printed.Contains(PrintedKey(row, pendingState))) remaining.ImportRow(row);
            return remaining;
        }

        public static void RecordPrinted(DataRow[] batch, string pendingState) =>
            File.AppendAllLines(PrintedLogPath(), batch.Select(row => $"{DateTime.Today:yyyy-MM-dd};{PrintedKey(row, pendingState)}"));

        private static HashSet<string> PrintedKeys() =>
            File.Exists(PrintedLogPath())
                ? File.ReadAllLines(PrintedLogPath()).Where(line => line.Contains(';')).Select(line => line.Substring(line.IndexOf(';') + 1)).ToHashSet()
                : new HashSet<string>();

        // Key from Lectio ID and class (read by column name).
        private static string PrintedKey(DataRow row, string pendingState) =>
            pendingState + ";" + StudentPersistence.Hash(ExtractColumns.StudentIdOf(row) + "|" + ExtractColumns.Text(row, ExtractColumns.ClassName));

        // Students listed here (column 'Elev navn') get no letter; everything else about them is processed as normal.
        public const string ExclusionListFileName = "Fremmøde - elever der udelades.xlsx";
        public const string ExclusionNameColumn = "Elev navn";

        public static string ExclusionListPath() => Path.Combine(Config.Values.LetterFolder, ExclusionListFileName);

        public static List<string> ExcludedNames(DataTable exclusionList)
        {
            if (!exclusionList.Columns.Contains(ExclusionNameColumn))
                throw new InvalidOperationException($"{ExclusionListFileName} has no column '{ExclusionNameColumn}'.");
            // The SME mail lists every name on the list, not only students whose letter is held back.
            SmeReport.SetExclusionListNames(exclusionList.Rows.Cast<DataRow>().Select(row => Convert.ToString(row[ExclusionNameColumn])));
            return exclusionList.Rows.Cast<DataRow>().Select(row => NormalizeName(Convert.ToString(row[ExclusionNameColumn])))
                .Where(name => name.Length > 0).Distinct().ToList();
        }

        // Navn column of a pending workbook row.
        public static bool IsExcluded(List<string> excludedNames, DataRow pendingRow) =>
            excludedNames.Contains(NormalizeName(ExtractColumns.Text(pendingRow, ExtractColumns.Name)));

        public static DataRow[] ExcludedRows(DataTable pendingRows, List<string> excludedNames) =>
            pendingRows.Rows.Cast<DataRow>().Where(row => IsExcluded(excludedNames, row)).ToArray();

        // Merge data for Word: students who get a letter, every value as text. Word mail merge reads raw cell values,
        // so numbers are pre-formatted (max 2 decimals, fewer when exact) to avoid e.g. 6,2000000000000002.
        public static DataTable LetterRows(DataTable pendingRows, List<string> excludedNames)
        {
            var letters = new DataTable(pendingRows.TableName);
            foreach (DataColumn column in pendingRows.Columns) letters.Columns.Add(column.ColumnName, typeof(string));
            foreach (DataRow row in pendingRows.Rows)
                if (!IsExcluded(excludedNames, row)) letters.Rows.Add(row.ItemArray.Select(MergeText).ToArray());
            return letters;
        }

        private static object MergeText(object value)
        {
            var danish = CultureInfo.GetCultureInfo("da-DK");
            switch (value)
            {
                case null or DBNull: return "";
                case double or float or decimal or int or long or short:
                    return Math.Round(Convert.ToDecimal(value, CultureInfo.InvariantCulture), 2, MidpointRounding.AwayFromZero).ToString("0.##", danish);
                case string text:
                    text = text.Trim();
                    // A number read back as invariant text (e.g. "6.2000000000000002"). Plain digits are left alone (keeps leading zeros).
                    if ((text.Contains('.') || text.Contains('E')) &&
                        decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number))
                        return Math.Round(number, 2, MidpointRounding.AwayFromZero).ToString("0.##", danish);
                    return text;
                default: return Convert.ToString(value, danish);
            }
        }

        public static string ExcludedMessage(DataRow pendingRow, string templatePath) =>
            $"Elev {ExtractColumns.Text(pendingRow, ExtractColumns.Name)} er i udeladelseslisten og vil ikke modtage brev {Path.GetFileNameWithoutExtension(templatePath)}";

        // Case-insensitive, ignores extra spaces.
        private static string NormalizeName(string name) =>
            string.Join(" ", (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

        // ...\_yyyy_MM_dd\PendingSanctions\x.xlsx -> ...\_yyyy_MM_dd\MergedLetters
        public static string MergedLettersFolder(string workbookPath) =>
            Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(workbookPath)), "MergedLetters");

        // Where the merged Word letters are saved for people: Preview letters to verify, Full run letters to send.
        // <LetterFolder>\Genererede breve\Preview|Til afsendelse\yyyy_MM_dd\kl HH_mm_ss. Created if missing.
        // One folder per run: the time is taken once (first use) and reused for every letter of the run, so a run that
        // takes several minutes still writes all its letters into the same folder. A second run gets its own folder.
        public static string GeneratedLettersFolder() =>
            Directory.CreateDirectory(Path.Combine(Config.Values.LetterFolder, GeneratedLettersSubfolder())).FullName;

        // "...\<last part of LetterFolder>\Genererede breve\Til afsendelse\yyyy_MM_dd\kl HH_mm_ss", for the SME mail.
        public static string GeneratedLettersDisplayPath() =>
            Path.Combine("...", Path.GetFileName(Config.Values.LetterFolder.TrimEnd('\\', '/')), GeneratedLettersSubfolder());

        private static DateTime? generatedLettersTime;

        private static string GeneratedLettersSubfolder()
        {
            DateTime time = generatedLettersTime ??= DateTime.Now;
            return Path.Combine("Genererede breve", ExecutionMode.IsPreview ? "Preview" : "Til afsendelse",
                time.ToString("yyyy_MM_dd"), "kl " + time.ToString("HH_mm_ss"));
        }

        // Merged Word document for one IMS batch, readable for office staff, e.g. "Brev 1_batch_01_af_02_dato_2026_12_18.docx".
        // runStamp is "yyyy-MM-dd_HHmmss"; only the date is used (the run's time is the folder name).
        public static string MergedLetterFileName(string pendingState, int batchNumber, int batchCount, string runStamp)
        {
            string letter = pendingState switch
            {
                nameof(StudentState.Letter1Pending) => "Brev 1",
                nameof(StudentState.Letter2Pending) => "Brev 2",
                nameof(StudentState.Letter3Pending) => "Brev 3",
                _ => pendingState,
            };
            string date = runStamp.Split('_')[0].Replace('-', '_');
            return $"{letter}_batch_{batchNumber:00}_af_{batchCount:00}_dato_{date}.docx";
        }

        // Danish reason for the SME mail when a batch fails. Any other failure is reported as an IMS print failure;
        // the details are in the error mail and the log.
        public static string NotSentReason(Exception failure, string templatePath) =>
            failure is FileNotFoundException notFound && string.Equals(notFound.FileName, templatePath, StringComparison.OrdinalIgnoreCase)
                ? $"Flettebrev blev ikke fundet: {Path.GetFileName(templatePath)}"
                : "udskrivning til IMS fejlede";

        // Word mail merge of workbook rows firstRecord..lastRecord (1-based, sheet Ark1) into one document.
        public static void MergeLetters(string templatePath, string workbookPath, int firstRecord, int lastRecord, string outputPath)
        {
            // Templates must be plain Word documents with merge fields and no stored data source (a stored one makes Word show dialogs).
            if (!File.Exists(templatePath)) throw new FileNotFoundException($"Letter template not found: {Path.GetFileName(templatePath)} ({templatePath})", templatePath);
            dynamic word = null, template = null, merged = null;
            try
            {
                word = Activator.CreateInstance(Type.GetTypeFromProgID("Word.Application")
                    ?? throw new InvalidOperationException("Microsoft Word is not installed."));
                word.Visible = false;
                word.DisplayAlerts = 0; // wdAlertsNone
                template = word.Documents.Open(templatePath, false, true, false); // ConfirmConversions, ReadOnly, AddToRecentFiles
                template.MailMerge.MainDocumentType = 0; // wdFormLetters
                template.MailMerge.OpenDataSource(Name: workbookPath, ConfirmConversions: false, ReadOnly: true, LinkToSource: true,
                    AddToRecentFiles: false,
                    Connection: $"Provider=Microsoft.ACE.OLEDB.12.0;User ID=Admin;Data Source={workbookPath};Mode=Read;Extended Properties=\"HDR=YES;IMEX=1;\";",
                    SQLStatement: "SELECT * FROM `Ark1$`", SubType: 1); // wdMergeSubTypeAccess
                template.MailMerge.Destination = 0; // wdSendToNewDocument
                template.MailMerge.SuppressBlankLines = true;
                template.MailMerge.DataSource.FirstRecord = firstRecord;
                template.MailMerge.DataSource.LastRecord = lastRecord;
                template.MailMerge.Execute(false);
                merged = word.ActiveDocument;
                merged.SaveAs2(outputPath, 16); // wdFormatDocumentDefault (.docx)
            }
            finally
            {
                if (merged != null) { merged.Close(false); Marshal.FinalReleaseComObject(merged); }
                if (template != null) { template.Close(false); Marshal.FinalReleaseComObject(template); }
                if (word != null) { word.Quit(false); Marshal.FinalReleaseComObject(word); }
            }
        }
    }
}
