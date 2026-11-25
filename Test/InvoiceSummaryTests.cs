using _0nline.Biller.DL.Contract.Enums;
using _0nline.Biller.DL.Contract.Models;

namespace _0nline.Biller.Test;

/// <summary>
/// The dashboard reads one summary shape. A status with no rows must still be
/// present as zero, and "outstanding" means sent but not paid, not merely finalized.
/// </summary>
public class InvoiceSummaryTests
{
    [Fact]
    public void CountsMapOntoStatusesAndMissingStatusesAreZero()
    {
        var counts = new Dictionary<short, int>
        {
            [(short)InvoiceStatus.Draft] = 2,
            [(short)InvoiceStatus.Finalized] = 1,
            [(short)InvoiceStatus.Issued] = 3,
            [(short)InvoiceStatus.Viewed] = 1,
            [(short)InvoiceStatus.Paid] = 4,
            [(short)InvoiceStatus.Cancelled] = 1
        };

        var summary = InvoiceSummary.FromCounts(counts);

        Assert.Equal(12, summary.Total);
        Assert.Equal(2, summary.Draft);
        Assert.Equal(1, summary.Finalized);
        Assert.Equal(3, summary.Issued);
        Assert.Equal(1, summary.Viewed);
        Assert.Equal(4, summary.Paid);
        Assert.Equal(1, summary.Cancelled);
        Assert.Equal(4, summary.Outstanding);
    }

    [Fact]
    public void AnEmptySetIsAllZero()
    {
        var summary = InvoiceSummary.FromCounts(new Dictionary<short, int>());

        Assert.Equal(0, summary.Total);
        Assert.Equal(0, summary.Draft);
        Assert.Equal(0, summary.Outstanding);
    }

    [Fact]
    public void FinalizedIsNotOutstandingUntilItIsSent()
    {
        var summary = InvoiceSummary.FromCounts(new Dictionary<short, int>
        {
            [(short)InvoiceStatus.Finalized] = 5
        });

        Assert.Equal(5, summary.Finalized);
        Assert.Equal(0, summary.Outstanding);
    }
}
