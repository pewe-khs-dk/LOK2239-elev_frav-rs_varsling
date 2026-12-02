using System;
using System.Globalization;

namespace LOK2239
{
    public static class Formatting
    {
        public static string Timestamp() => "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "]";
    }
}
