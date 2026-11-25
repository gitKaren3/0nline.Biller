using _0nline.Biller.DL.Contract.Enums;

namespace _0nline.Biller.DL.Contract.Models
{
    /// <summary>
    /// Invoice counts by status, for the dashboard. It is a report shape, not a
    /// page: the dashboard needs "how many of each", not the rows themselves.
    /// </summary>
    public sealed record InvoiceSummary
    {
        /// <summary>Every invoice in the tenant, whatever its status.</summary>
        public int Total { get; init; }

        public int Draft { get; init; }
        public int Finalized { get; init; }
        public int Issued { get; init; }
        public int Viewed { get; init; }
        public int Paid { get; init; }
        public int Cancelled { get; init; }

        /// <summary>
        /// Invoices that have left the building but are not paid or cancelled.
        /// A finalized invoice has not been sent yet, so it is not outstanding.
        /// </summary>
        public int Outstanding => Issued + Viewed;

        /// <summary>
        /// Maps a status-id count (as returned by a grouped query) onto the shape
        /// the dashboard reads. A status with no rows is zero, not absent.
        /// </summary>
        public static InvoiceSummary FromCounts(IReadOnlyDictionary<short, int> counts)
        {
            ArgumentNullException.ThrowIfNull(counts);

            return new InvoiceSummary
            {
                Total = counts.Values.Sum(),
                Draft = Count(counts, InvoiceStatus.Draft),
                Finalized = Count(counts, InvoiceStatus.Finalized),
                Issued = Count(counts, InvoiceStatus.Issued),
                Viewed = Count(counts, InvoiceStatus.Viewed),
                Paid = Count(counts, InvoiceStatus.Paid),
                Cancelled = Count(counts, InvoiceStatus.Cancelled)
            };
        }

        private static int Count(IReadOnlyDictionary<short, int> counts, InvoiceStatus status)
            => counts.TryGetValue((short)status, out int count) ? count : 0;
    }
}
