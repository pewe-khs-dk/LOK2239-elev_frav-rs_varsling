using System.Collections.Generic;

namespace LOK2239
{
    public static class StudentActionDebug
    {
        public static List<string> List { get; set; } = [];
        
        public static List<string> Add(string message)
        {
            message = $"{Formatting.Timestamp()}> {message}";
            List.Add(message);
            return List;
        }
    }
}
