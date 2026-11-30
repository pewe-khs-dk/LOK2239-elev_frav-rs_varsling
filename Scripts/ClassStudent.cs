using System;
using System.Collections.Generic;

namespace LOK2239
{
    public class ClassStudent
    {
        public string Id { get; set; }
        public string ClassName { get; set; }
        public string Name { get; set; }
        public float CurrentPercentage { get; set; }
        public float ModuleCountSincePeriodStart { get; set; }
        public DateOnly DateCreation { get; set; }
        public DateOnly? DateLatestLetter { get; set; }
        [Newtonsoft.Json.JsonConverter(typeof(Newtonsoft.Json.Converters.StringEnumConverter))]
        public StudentState State { get; set; } = StudentState.NoRemarks;
        public bool ViolationHandlingPending { get; set; } // Will be set in first pass (ProcessNewStudent and ProcessStudentWithHistory) and reset after violation is handled
        public List<ViolationData> Violations { get; set; } = [];
    }
}
