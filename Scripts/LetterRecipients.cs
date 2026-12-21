using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LOK2239
{
    // A student whose sent letter still needs a note on the Lectio absence page.
    public class LetterRecipient
    {
        public string FilePath { get; init; }
        public string StudentId { get; init; }
        public string ClassName { get; init; }
        public string StudentName { get; init; }
        // The letter the note is about: Letter1Sent, Letter2Sent or Letter3Sent.
        public StudentState State { get; init; }
        public string Label => $"[{ClassName}] [{StudentName}] ({State})";
    }

    // Students waiting for a Lectio note, read from the saved student JSON files (ClassStudent.LectioNotePendingFor).
    // Because the "pending" mark is stored per student, a stopped or failed run simply adds the missing notes on the
    // next run, and notes already saved are never added again.
    public static class LetterRecipients
    {
        public static List<LetterRecipient> List { get; private set; } = new();

        // Call before the note step. Student files are <folder>\<class>_<hash>\<name>_<hash>.json.
        public static void Load()
        {
            var recipients = new List<LetterRecipient>();
            string folder = Config.Values.PersistenceFolder;
            if (Directory.Exists(folder))
            {
                foreach (string file in Directory.GetDirectories(folder).SelectMany(classFolder => Directory.GetFiles(classFolder, "*.json")))
                {
                    try
                    {
                        ClassStudent student = StudentPersistence.FromJson(File.ReadAllText(file));
                        if (student.LectioNotePendingFor is StudentState state)
                            recipients.Add(new LetterRecipient
                            {
                                FilePath = file,
                                StudentId = student.StudentId,
                                ClassName = student.ClassName,
                                StudentName = student.StudentName,
                                State = state,
                            });
                    }
                    catch (Exception e)
                    {
                        Errors.Add($"Could not read student file {file} for the Lectio note step: {e.Message}");
                    }
                }
            }
            List = recipients.OrderBy(r => r.ClassName).ThenBy(r => r.StudentName).ToList();
        }

        // Call right after the note is saved in Lectio.
        public static void MarkNoteAdded(LetterRecipient recipient)
        {
            if (ExecutionMode.IsPreview) throw new InvalidOperationException("Preview run: Lectio notes must never be added.");
            ClassStudent student = StudentPersistence.FromJson(File.ReadAllText(recipient.FilePath));
            StudentActions.RecordLectioNote(student);
            // Same as WriteStudentJson.xaml: write a temporary file first, so a stop never leaves a half-written student.
            File.WriteAllText(recipient.FilePath + ".tmp", StudentPersistence.ToJson(student));
            File.Move(recipient.FilePath + ".tmp", recipient.FilePath, true);
        }
    }
}
