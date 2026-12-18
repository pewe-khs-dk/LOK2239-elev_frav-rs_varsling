using System;

namespace LOK2239
{
    public enum StudentActionType
    {
        AbsenceViolation, // An absence check found a violation and a letter became pending.
        LetterSent,       // The pending letter was sent.
        LetterExcluded,   // The pending letter was not sent because the student was on the exclusion list.
        LectioNoteAdded,  // The note about the sent letter was saved on the student's absence page in Lectio.
    }

    // One event in a student's history. Kept in the student JSON so each entry can later be formatted as a Danish sentence on its own.
    public class StudentAction
    {
        public DateOnly Date { get; set; }
        public DateTime Timestamp { get; set; }            // Local time the entry was added.
        public StudentActionType Type { get; set; }
        public string ClassName { get; set; }              // The class (hold) the letter concerns.
        public StudentState State { get; set; }            // The student's state right after the action.
        public decimal? AbsencePercentage { get; set; }    // Absence percentage for the sanction period.
        public decimal? HeldModuleCount { get; set; }      // Modules held in the sanction period.
        public decimal? AbsenceModuleCount { get; set; }   // Absence modules in the sanction period.
        public DateOnly? PeriodStartDate { get; set; }     // Start of the sanction period; empty for letter 1 (school year start).
    }

    public static class StudentActions
    {
        // Call after the new pending state and sanction values are set on the student.
        public static void RecordViolation(ClassStudent student)
        {
            student.Actions.Add(Create(student, StudentActionType.AbsenceViolation));
            DebugLimit.CountViolation();
        }

        // Call after the sent state is set on the student.
        // A sent (not excluded) letter also needs a note in Lectio; that step runs after the whole letter stage.
        public static void RecordLetter(ClassStudent student, bool excluded)
        {
            student.Actions.Add(Create(student, excluded ? StudentActionType.LetterExcluded : StudentActionType.LetterSent));
            student.LectioNotePendingFor = excluded ? null : student.State;
        }

        public static void RecordLectioNote(ClassStudent student)
        {
            student.Actions.Add(Create(student, StudentActionType.LectioNoteAdded));
            student.LectioNotePendingFor = null;
        }

        private static StudentAction Create(ClassStudent student, StudentActionType type) => new()
        {
            Date = DateOnly.FromDateTime(DateTime.Today),
            Timestamp = DateTime.Now,
            Type = type,
            ClassName = student.ClassName,
            State = student.State,
            AbsencePercentage = student.LastSanctionAbsencePercentage,
            HeldModuleCount = student.SanctionPeriodHeldModuleCount,
            AbsenceModuleCount = student.SanctionPeriodAbsenceModuleCount,
            PeriodStartDate = student.SanctionPeriodStartDate,
        };
    }
}
