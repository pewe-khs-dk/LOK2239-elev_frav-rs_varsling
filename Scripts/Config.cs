using System;
using System.Collections.Generic;
using System.IO;

namespace LOK2239
{
    /// <summary>
    /// Config values read from assets. Lectio credentials are read from a Credential asset.
    /// </summary>
    public class Values
    {
        public string InstitutionId;
        public string EmailAddressSME;
        public string EmailAddressOnError;
        public string EmailAddressOnPreview;
        public string EmailAddressForStudentActionsDebug;
        public string PersistenceFolder;
        public string LetterFolder;
        public string Letter1Name;
        public string Letter2Name;
        public string Letter3Name;
        // Text files (in LetterFolder) with the Lectio student note for each letter, e.g. 'Elev note tekst - 1. brev.txt'.
        public string StudentNote1TextName;
        public string StudentNote2TextName;
        public string StudentNote3TextName;
        public string StudentNoteInitials;
    }
    
    public static class Config
    {   
        public static Values Values { get; set; }

        public static void LoadFromJson(string configJson)
        {
            Values = Newtonsoft.Json.JsonConvert.DeserializeObject<Values>(configJson) ?? throw new System.Exception($"Could not parse config JSON: {configJson}");

            // There is no simple way to check if we run locally from Studio, or from Orchestrator. If you run locally, MANUALLY create the path in 'const localPath'
            // as seen below. If this path exists on disk, that will be used instead of the path from the Orchestrator asset. If it doesn't exist, the path from
            // asset in Orchestrator will be used. This enables us to run locally, while still using the correct path from the asset when running from Orchestrator.
            string localPath = @"C:\RPA\2239";
            bool isRunningLocally = Directory.Exists(localPath);
            if (isRunningLocally)
            {
                Values.PersistenceFolder = localPath;
            }
            
            string lettersLocalPath = Path.Combine(localPath, "LettersForLocalDevelopment");
            bool hasLocalLetters = Directory.Exists(lettersLocalPath);
            if (hasLocalLetters)
            {
                Values.LetterFolder = lettersLocalPath;
            }

            // Add current school year (ex 2026-2027) to persistence path.
            DateTime midJuly = new DateTime(DateTime.Now.Year, 7, 15);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            string schoolYear = DateTime.UtcNow > midJuly ? $"{today.Year}-{today.Year + 1}" : $"{today.Year - 1}-{today.Year}";
            Values.PersistenceFolder = Path.Combine(Values.PersistenceFolder, schoolYear);
            
            if (string.IsNullOrEmpty(Values.InstitutionId)) throw new System.Exception($"Missing value {nameof(Values.InstitutionId)} from config JSON");
            if (string.IsNullOrEmpty(Values.EmailAddressSME)) throw new System.Exception($"Missing value {nameof(Values.EmailAddressSME)} from config JSON");
            if (string.IsNullOrEmpty(Values.EmailAddressOnError)) throw new System.Exception($"Missing value {nameof(Values.EmailAddressOnError)} from config JSON");
            if (string.IsNullOrEmpty(Values.EmailAddressOnPreview)) throw new System.Exception($"Missing value {nameof(Values.EmailAddressOnPreview)} from config JSON");
            if (string.IsNullOrEmpty(Values.EmailAddressForStudentActionsDebug)) throw new System.Exception($"Missing value {nameof(Values.EmailAddressForStudentActionsDebug)} from config JSON");
            if (string.IsNullOrEmpty(Values.PersistenceFolder)) throw new System.Exception($"Missing value {nameof(Values.PersistenceFolder)} from config JSON");
            if (string.IsNullOrEmpty(Values.LetterFolder)) throw new System.Exception($"Missing value {nameof(Values.LetterFolder)} from config JSON");
            if (string.IsNullOrEmpty(Values.Letter1Name)) throw new System.Exception($"Missing value {nameof(Values.Letter1Name)} from config JSON");
            if (string.IsNullOrEmpty(Values.Letter2Name)) throw new System.Exception($"Missing value {nameof(Values.Letter2Name)} from config JSON");
            if (string.IsNullOrEmpty(Values.Letter3Name)) throw new System.Exception($"Missing value {nameof(Values.Letter3Name)} from config JSON");
            if (string.IsNullOrEmpty(Values.StudentNote1TextName)) throw new System.Exception($"Missing value {nameof(Values.StudentNote1TextName)} from config JSON");
            if (string.IsNullOrEmpty(Values.StudentNote2TextName)) throw new System.Exception($"Missing value {nameof(Values.StudentNote2TextName)} from config JSON");
            if (string.IsNullOrEmpty(Values.StudentNote3TextName)) throw new System.Exception($"Missing value {nameof(Values.StudentNote3TextName)} from config JSON");
            if (string.IsNullOrEmpty(Values.StudentNoteInitials)) throw new System.Exception($"Missing value {nameof(Values.StudentNoteInitials)} from config JSON");

            LoadStudentNoteTexts();
        }

        // Student note text per sent letter, read once at startup so a missing or empty file stops the run before anything is sent.
        private static readonly Dictionary<StudentState, string> studentNoteTexts = new();

        private static void LoadStudentNoteTexts()
        {
            studentNoteTexts.Clear();
            studentNoteTexts[StudentState.Letter1Sent] = ReadStudentNoteText(Values.StudentNote1TextName);
            studentNoteTexts[StudentState.Letter2Sent] = ReadStudentNoteText(Values.StudentNote2TextName);
            studentNoteTexts[StudentState.Letter3Sent] = ReadStudentNoteText(Values.StudentNote3TextName);
        }

        private static string ReadStudentNoteText(string fileName)
        {
            string path = Path.Combine(Values.LetterFolder, fileName);
            if (!File.Exists(path)) throw new System.Exception($"Student note text file '{fileName}' not found in folder {Values.LetterFolder}.");
            string text = File.ReadAllText(path, System.Text.Encoding.UTF8).Trim();
            if (string.IsNullOrWhiteSpace(text)) throw new System.Exception($"Student note text file '{fileName}' in folder {Values.LetterFolder} is empty. A note is required to run.");
            return text;
        }

        // The Lectio student note text for the letter the student got in this run (Letter1Sent, Letter2Sent or Letter3Sent).
        public static string StudentNoteText(StudentState sentState) =>
            studentNoteTexts.TryGetValue(sentState, out string text)
                ? text
                : throw new System.Exception($"There is no student note text for state {sentState}.");
    }
}
