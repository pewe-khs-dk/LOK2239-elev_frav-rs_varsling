using System;
using System.Collections.Generic;

namespace LOK2239
{
    public class ClassStudent
    {
        public string StudentName { get; set; }
        public string ClassName { get; set; }
        // Lectio "Elev (LectioID)" from the extract. Identifies the student (file name, matching) and opens the student
        // in Lectio. CPR is deliberately not stored (GDPR).
        public string StudentId { get; set; }
        public StudentState State { get; set; }
        // The sent letter (Letter1Sent/2/3) whose Lectio note is still missing; null when there is nothing to add.
        // Set when a letter is sent, cleared when the note is saved in Lectio. Lets a stopped run add the missing notes later.
        public StudentState? LectioNotePendingFor { get; set; }

        public DateOnly? LastSanctionDate { get; set; }
        public decimal LastSanctionHeldModuleCount { get; set; }
        public decimal LastSanctionAbsenceModuleCount { get; set; }
        public decimal LastSanctionAbsencePercentage { get; set; }
        public decimal? SanctionPeriodHeldModuleCount { get; set; }
        public decimal? SanctionPeriodAbsenceModuleCount { get; set; }
        public decimal? SanctionYearModuleCount { get; set; }
        // Date of the previous sanction, i.e. start of the period the current pending sanction covers. Null for Letter 1.
        public DateOnly? SanctionPeriodStartDate { get; set; }
        
        public DateOnly? LastCheckDate { get; set; }
        public decimal LastCheckModuleCount { get; set; }
        public decimal LastCheckAbsencePercentage { get; set; }

        // History of violations and letters, oldest first. Used later for the Danish summary to the studievejleder.
        public List<StudentAction> Actions { get; set; } = new();
    }
}
