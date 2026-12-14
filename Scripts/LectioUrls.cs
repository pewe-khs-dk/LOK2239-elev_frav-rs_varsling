using System;

namespace LOK2239
{
    // Lectio page addresses. Always built from the configured institution ID.
    public static class LectioUrls
    {
        // The student's absence page, where the note about the letter will be added.
        public static string StudentAbsencePage(string studentId) =>
            string.IsNullOrWhiteSpace(studentId)
                ? throw new ArgumentException("Student has no Lectio ID.", nameof(studentId))
                : $"https://www.lectio.dk/lectio/{Config.Values.InstitutionId}/subnav/fravaerelev.aspx?elevid={Uri.EscapeDataString(studentId.Trim())}";
    }
}
