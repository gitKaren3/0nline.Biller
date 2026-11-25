using Microsoft.AspNetCore.Mvc;

namespace _0nline.Biller.Api.Lib
{
    /// <summary>
    /// The dashboard's invoice counts. It is a report, not a page: one grouped
    /// statement answers "how many of each" without loading the rows.
    /// </summary>
    public partial class InvoiceController
    {
        [HttpGet("summary")]
        public async Task<IActionResult> Summary()
        {
            var result = await BaseService.GetSummaryAsync();
            return Ok(result);
        }
    }
}
