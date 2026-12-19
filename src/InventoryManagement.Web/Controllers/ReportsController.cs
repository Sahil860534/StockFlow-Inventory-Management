using InventoryManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagement.Web.Controllers;

[Authorize(Policy = "RequireManagerOrAdmin")]
public class ReportsController : Controller
{
    private readonly InventoryService _inventory;

    public ReportsController(InventoryService inventory)
    {
        _inventory = inventory;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await _inventory.BuildReportsAsync(ct);
        return View(model);
    }
}
