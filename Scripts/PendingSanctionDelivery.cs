using System;
using System.Collections.Generic;
using System.Data;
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

        // ...\_yyyy_MM_dd\PendingSanctions\x.xlsx -> ...\_yyyy_MM_dd\MergedLetters
        public static string MergedLettersFolder(string workbookPath) =>
            Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(workbookPath)), "MergedLetters");

        // Word mail merge of workbook rows firstRecord..lastRecord (1-based, sheet Ark1) into one document.
        public static void MergeLetters(string templatePath, string workbookPath, int firstRecord, int lastRecord, string outputPath)
        {
            // Templates must be plain Word documents with merge fields and no stored data source (a stored one makes Word show dialogs).
            if (!File.Exists(templatePath)) throw new FileNotFoundException("Letter template not found.", templatePath);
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
