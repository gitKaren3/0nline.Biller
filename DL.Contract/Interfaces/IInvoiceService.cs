using _0nline.Shared.Contract.Interfaces.DL;
using _0nline.Shared.Contract.Models;
using _0nline.Biller.DL.Contract.Models;
using _0nline.Biller.DL.Contract.Models.db;
using System.Linq;

namespace _0nline.Biller.DL.Contract.Interfaces
{
    public interface IInvoiceService : IDLReadableService<Invoice>, IDLWritableService<Invoice>
    {
        /// <summary>
        /// Invoice counts by status, for the dashboard.
        /// </summary>
        /// <remarks>
        /// A default implementation counts the table read, so a fake in a test
        /// compiles without growing this method. The server overrides it with one
        /// grouped statement and the browser calls a dedicated endpoint.
        /// </remarks>
        async Task<Result<InvoiceSummary>> GetSummaryAsync()
        {
            var all = await GetAllAsync();
            if (!all.Successful || all.Value is null)
                return Result<InvoiceSummary>.Failure(all.ErrorCode, all.Errors);

            var counts = all.Value
                .GroupBy(invoice => invoice.InvoiceStatusID)
                .ToDictionary(group => group.Key, group => group.Count());

            return Result<InvoiceSummary>.Success(InvoiceSummary.FromCounts(counts));
        }

        /// <summary>
        /// The invoice list, newest first (ID descending), one page at a time.
        /// </summary>
        /// <remarks>
        /// This is the app-specific sort that the generic <c>GetPageAsync</c> cannot
        /// express: the order is a <c>DbSort&lt;Invoice&gt;</c> chosen in code, never
        /// a column name supplied by the caller.
        /// </remarks>
        Task<Result<PageOf<Invoice>>> GetRecentPageAsync(int page, int pageSize);

        /// <summary>
        /// One page of invoices matching a search, newest first. The text term is
        /// matched against the invoice number, contact name and company name; the date
        /// range and statuses narrow the same result.
        /// </summary>
        Task<Result<PageOf<Invoice>>> SearchPageAsync(
            InvoiceSearch search, int page, int pageSize);

        /// <summary>
        /// Finalizes a draft. A finalized invoice can no longer be edited and is
        /// the state from which a link can be sent.
        /// </summary>
        Task<Result<Invoice>> FinalizeAsync(int id);

        /// <summary>
        /// Renders the current saved invoice as a PDF without creating a snapshot
        /// and without recording an access. Used by the editor's preview.
        /// </summary>
        Task<Result<byte[]>> PreviewAsync(int id);

        /// <summary>
        /// Renders the invoice supplied by the editor without saving it. This lets a
        /// draft be previewed with its in-memory edits; the save still owns numbering,
        /// validation and persistence.
        /// </summary>
        Task<Result<byte[]>> PreviewDraftAsync(Invoice invoice);

        /// <summary>
        /// The number the next invoice would draw, without consuming it. The editor
        /// shows it before saving; the create still allocates and checks.
        /// </summary>
        Task<Result<InvoiceNumberPreview>> PeekInvoiceNumberAsync();

        /// <summary>
        /// Whether a number is already used in this tenant. Advisory only - the save is
        /// the guarantee - and an invoice's own number is not a clash.
        /// </summary>
        Task<Result<bool>> InvoiceNumberExistsAsync(string? number, int excludeInvoiceId = 0);

        /// <summary>
        /// The last quantity used for this contact, company and rate type, excluding
        /// drafts and cancelled invoices. Null when there is no history.
        /// </summary>
        Task<Result<decimal?>> LastQuantityAsync(
            int contactId, int? companyId, short rateTypeId, int excludeInvoiceId = 0);
    }
}
