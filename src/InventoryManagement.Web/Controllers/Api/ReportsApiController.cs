using InventoryManagement.Web.Repositories.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagement.Web.Controllers.Api;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = "RequireManagerOrAdmin")]
[IgnoreAntiforgeryToken]
public class ReportsApiController : ControllerBase
{
    private readonly IAdoInventoryRepository _ado;

    public ReportsApiController(IAdoInventoryRepository ado)
    {
        _ado = ado;
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
        => Ok(await _ado.GetDashboardSummaryAsync(ct));

    [HttpGet("low-stock")]
    public async Task<IActionResult> GetLowStock([FromQuery] int limit = 15, CancellationToken ct = default)
        => Ok(await _ado.GetLowStockProductsAsync(Math.Clamp(limit, 1, 100), ct));

    [HttpGet("category-valuations")]
    public async Task<IActionResult> GetCategoryValuations(CancellationToken ct)
        => Ok(await _ado.GetCategoryValuationsAsync(ct));

    [HttpGet("monthly-movements")]
    public async Task<IActionResult> GetMonthlyMovements([FromQuery] int months = 6, CancellationToken ct = default)
        => Ok(await _ado.GetMonthlyMovementsAsync(Math.Clamp(months, 1, 24), ct));
}
