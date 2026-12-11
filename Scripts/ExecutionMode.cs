using System;
using System.IO;

namespace LOK2239
{
    // Run mode from Main's in_ExecutionMode argument (set when the job is started from Orchestrator).
    //  - Preview: the whole process runs on a copy of the school-year folder ("<folder>_Preview", replaced each run),
    //    so students, Excel exports, merged letters and sent states can be inspected without touching real data.
    //    Mails go to EmailAddressOnPreview, and letters must never be printed/sent (IMS print is not implemented yet).
    //  - Full: runs on the real data and sends actual letters to students.
    public static class ExecutionMode
    {
        public const string Preview = "Preview";
        public const string Full = "Full";
        public const string PreviewSuffix = "_Preview";

        public static string Mode { get; private set; } = Preview;

        // Anything but an explicit Full run is treated as Preview.
        public static bool IsPreview => Mode != Full;

        // Call once, right after the configuration is loaded. Returns the folder the run will use.
        public static string Prepare(string executionMode)
        {
            Mode = executionMode is Preview or Full
                ? executionMode
                : throw new ArgumentException("Argument in_ExecutionMode must be set to 'Preview' (only notify what would have been done in a full run) " +
                                              "or 'Full' (run everything, send actual letters to students).");
            if (!IsPreview) return Config.Values.PersistenceFolder;

            string realFolder = Config.Values.PersistenceFolder.TrimEnd('\\', '/');
            string copyFolder = realFolder + PreviewSuffix;
            if (Directory.Exists(copyFolder)) Directory.Delete(copyFolder, true); // Only ever the "_Preview" copy.
            Directory.CreateDirectory(copyFolder);
            if (Directory.Exists(realFolder)) CopyFolder(realFolder, copyFolder);

            Config.Values.PersistenceFolder = copyFolder;
            return copyFolder;
        }
        private static void CopyFolder(string source, string target)
        {
            foreach (string folder in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, folder)));
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
                if (!Path.GetFileName(file).StartsWith("~$", StringComparison.Ordinal)) // Skip Office lock files.
                    File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)));
        }
    }
}
