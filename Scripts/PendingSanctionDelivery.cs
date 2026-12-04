using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace LOK2239
{
    // Small helpers for delivering pending sanctions (Word merge + IMS). Workflows own the steps, logging and errors.
    public static class PendingSanctionDelivery
    {
        // IMS accepts at most 100 documents per batch.
        public const int ImsBatchSize = 100;

        public static List<DataRow[]> Batches(DataTable rows, int batchSize) =>
            rows.Rows.Cast<DataRow>().Chunk(batchSize).ToList();

        public static StudentState SentState(StudentState pending) => pending switch
        {
            StudentState.Letter1Pending => StudentState.Letter1Sent,
            StudentState.Letter2Pending => StudentState.Letter2Sent,
            StudentState.Letter3Pending => StudentState.Letter3Sent,
            StudentState.StudievejlederMailPending => StudentState.StudievejlederMailSent,
            _ => throw new InvalidOperationException($"State {pending} is not a pending sanction state."),
        };

        public static string StateChangedMessage(string className, string studentName, StudentState from, StudentState to) =>
            $"[{className}] [{studentName}] State changed from {from} to {to}.";
    }
}
