using System;

namespace LOK2239
{
    public class ViolationData
    {
        [Newtonsoft.Json.JsonConverter(typeof(Newtonsoft.Json.Converters.StringEnumConverter))]
        public StudentState StateAtTimeOfViolation { get; set; }
        public DateOnly? PeriodFirstDay { get; set; }
        public DateOnly PeriodLastDay { get; set; }
        public DateTime LoggedAtUtc { get; set; }
        public float AbsencePercentage { get; set; }
        public float ModuleCount { get; set; }
    }
}
