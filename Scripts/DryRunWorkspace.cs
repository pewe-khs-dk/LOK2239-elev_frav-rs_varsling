using System;
using System.IO;

namespace LOK2239
{
    // DryRun runs the whole process on a copy of the school-year folder ("<folder>_DryRun", replaced each run),
    // so students, Excel exports, merged letters and sent states can be inspected without touching real data.
    // Sending/printing letters must still be skipped in DryRun (IMS print is not implemented yet).
    public static class DryRunWorkspace
    {
        public const string Suffix = "_DryRun";

        public static bool IsDryRun => Config.Values.DryRun.GetValueOrDefault(true);

        // Call once, right after the configuration is loaded. Returns the folder the run will use.
        public static string Prepare()
        {
            if (!IsDryRun) return Config.Values.PersistenceFolder;

            string realFolder = Config.Values.PersistenceFolder.TrimEnd('\\', '/');
            string copyFolder = realFolder + Suffix;
            if (Directory.Exists(copyFolder)) Directory.Delete(copyFolder, true); // Only ever the "_DryRun" copy.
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
