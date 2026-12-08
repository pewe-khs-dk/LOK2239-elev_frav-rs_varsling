using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LOK2239
{
    // Danish texts for a student's action history. Used by the SME mail and later by the studievejleder mail.
    public static class StudentActionText
    {
        private static readonly CultureInfo Danish = CultureInfo.GetCultureInfo("da-DK");

        // Sent (and excluded) letters only, oldest first. Pending/violation entries are left out.
        public static List<StudentAction> SentActions(ClassStudent student) =>
            student.Actions.Where(action => IsSentLetter(action))
                .OrderBy(action => action.Timestamp).ThenBy(action => action.Date).ToList();

        public static List<string> SentLines(ClassStudent student) => SentActions(student).Select(ToDanish).ToList();

        public static bool IsSentLetter(StudentAction action) =>
            LetterName(action.State) != null && action.Type is StudentActionType.LetterSent or StudentActionType.LetterExcluded;

        // One sentence, e.g. "Varslingsbrev 1 afsendt 08-12-2026. Fravær 27,50 % (11 af 40 moduler) i perioden skoleårets start til 08-12-2026."
        public static string ToDanish(StudentAction action) =>
            $"{LetterName(action.State)} {Status(action)} {Date(action)}. Fravær {Percentage(action)} ({Modules(action)}) i perioden {Period(action)}.";

        public static string LetterName(StudentState state) => state switch
        {
            StudentState.Letter1Sent => "Varslingsbrev 1",
            StudentState.Letter2Sent => "Varslingsbrev 2",
            StudentState.Letter3Sent => "Varslingsbrev 3",
            StudentState.StudievejlederMailSent => "Mail til studievejleder",
            _ => null,
        };

        public static string Status(StudentAction action) =>
            action.Type == StudentActionType.LetterExcluded ? "udeladt (eleven er på udeladelseslisten)" : "afsendt";

        public static string Date(StudentAction action) => action.Date.ToString("dd-MM-yyyy", Danish);

        public static string Percentage(StudentAction action) =>
            action.AbsencePercentage.HasValue ? action.AbsencePercentage.Value.ToString("0.00", Danish) + " %" : "ukendt fravær";

        public static string Modules(StudentAction action) =>
            action.AbsenceModuleCount.HasValue && action.HeldModuleCount.HasValue
                ? $"{action.AbsenceModuleCount.Value.ToString("0.##", Danish)} af {action.HeldModuleCount.Value.ToString("0.##", Danish)} moduler"
                : "moduler ukendt";

        // No period start means the period began at the start of the school year.
        public static string Period(StudentAction action) =>
            $"{(action.PeriodStartDate.HasValue ? action.PeriodStartDate.Value.ToString("dd-MM-yyyy", Danish) : "skoleårets start")} til {Date(action)}";
    }
}
