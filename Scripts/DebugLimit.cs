namespace LOK2239
{
    // For testing: Main's in_DebugLimitNumberOfAbsentStudents stops student processing once this many new absence
    // violations have been recorded in the run, so the later steps (letters, notes) only handle a few students.
    // 0 (or less) = no limit (normal runs).
    public static class DebugLimit
    {
        public static int? MaxViolations { get; private set; }
        public static int Violations { get; private set; }

        public static bool Reached => MaxViolations.HasValue && Violations >= MaxViolations.Value;

        public static void Set(int limit)
        {
            Violations = 0;
            MaxViolations = limit > 0 ? limit : null;
        }

        public static void CountViolation() => Violations++;

        public static string Description =>
            MaxViolations.HasValue ? $"DEBUG: processing stops after {MaxViolations} new absence violation(s)." : "No debug limit on absence violations.";
    }
}
