using System;
using System.Collections.Generic;
using System.Data;

namespace LOK2239
{
    // A student who got a letter in this run.
    public class LetterRecipient
    {
        public string StudentId { get; init; }
        public string ClassName { get; init; }
        public string StudentName { get; init; }
        // The letter the student got in this run: Letter1Sent, Letter2Sent or Letter3Sent (StudievejlederMailSent later).
        public StudentState State { get; init; }
        public string Label => $"[{ClassName}] [{StudentName}] ({State})";
    }

    // Students who got a letter in this run. Collected while letters are sent; used afterwards to open each
    // student's absence page in Lectio (and later add a note there), once the whole letter stage is done.
    public static class LetterRecipients
    {
        public static List<LetterRecipient> List { get; } = new();

        // Pending workbook row (read by column name).
        public static void Add(DataRow row, string pendingState) =>
            List.Add(new LetterRecipient
            {
                StudentId = ExtractColumns.StudentIdOf(row),
                ClassName = ExtractColumns.Text(row, ExtractColumns.ClassName),
                StudentName = ExtractColumns.Text(row, ExtractColumns.Name),
                State = PendingSanctionDelivery.SentState(Enum.Parse<StudentState>(pendingState)),
            });
    }
}
