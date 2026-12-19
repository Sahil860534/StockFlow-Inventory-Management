using InventoryManagement.Web.Middleware;
using InventoryManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagement.Web.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly InventoryService _inventoryService;

    public HomeController(InventoryService inventoryService)
    {
        _inventoryService = inventoryService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = await _inventoryService.BuildDashboardAsync(ct);
        return View(model);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(string? cid = null)
    {
        ViewBag.CorrelationId = cid
            ?? HttpContext.Items[CorrelationAndTimingMiddleware.CorrelationHeader]?.ToString()
            ?? HttpContext.TraceIdentifier;
        return View();
    }
}
