using System;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace LOK2239
{
    public static class StudentPersistence
    {
        // <folder>\<class>_<hash(class)>\<name>_<hash(Lectio ID)>.json
        public static string GetFilePath(string persistenceFolder, string className, string studentName, string studentId)
        {
            if (string.IsNullOrWhiteSpace(persistenceFolder)) throw new ArgumentException("Persistence folder is missing.");
            if (string.IsNullOrWhiteSpace(className)) throw new ArgumentException("Class name is missing.");
            if (string.IsNullOrWhiteSpace(studentName)) throw new ArgumentException("Student name is missing.");
            if (string.IsNullOrWhiteSpace(studentId)) throw new ArgumentException("Student has no Lectio ID (Elev (LectioID)).");

            return Path.Combine(persistenceFolder,
                FriendlyName(className) + "_" + Hash(className),
                FriendlyName(studentName) + "_" + Hash(studentId.Trim()) + ".json");
        }

        public static string ToJson(ClassStudent student)
        {
            if (student == null) throw new ArgumentNullException(nameof(student));
            return JsonConvert.SerializeObject(student, Newtonsoft.Json.Formatting.Indented, new StringEnumConverter());
        }

        public static ClassStudent FromJson(string json)
        {
            ClassStudent student = JsonConvert.DeserializeObject<ClassStudent>(json, new StringEnumConverter())
                ?? throw new JsonSerializationException("Saved student JSON contains no student.");
            if (!Enum.IsDefined(student.State)) throw new JsonSerializationException("Saved student state is invalid.");
            return student;
        }

        public static decimal ReadNumber(object value)
        {
            if (value == null || value == DBNull.Value) throw new FormatException("A required absence number is missing.");
            // Excel numeric cells are numbers; "Fravær flet" is text with Danish separators ("27,50").
            return value is string text
                ? decimal.Parse(text.Trim(), NumberStyles.Number, CultureInfo.GetCultureInfo("da-DK"))
                : Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        }

        public static string Hash(string value)
        {
            // A stable 128-bit SHA-256 prefix keeps paths short without using process-dependent GetHashCode.
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).Substring(0, 32).ToLowerInvariant();
        }

        private static string FriendlyName(string value)
        {
            var result = new StringBuilder();
            foreach (char character in value)
            {
                result.Append(char.IsControl(character) || Array.IndexOf(Path.GetInvalidFileNameChars(), character) >= 0
                    ? '_' : character);
                if (result.Length == 32) break;
            }
            string name = result.ToString().Trim().TrimEnd('.', ' ');
            return string.IsNullOrEmpty(name) ? "unnamed" : name;
        }
    }
}
