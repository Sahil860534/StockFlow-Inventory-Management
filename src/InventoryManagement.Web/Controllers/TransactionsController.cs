using System.Security.Claims;
using System.Text;
using InventoryManagement.Web.Models;
using InventoryManagement.Web.Models.ViewModels;
using InventoryManagement.Web.Repositories.Interfaces;
using InventoryManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace InventoryManagement.Web.Controllers;

[Authorize]
public class TransactionsController : Controller
{
    private readonly InventoryService _inventory;
    private readonly IProductRepository _products;
    private readonly IAdoInventoryRepository _ado;

    public TransactionsController(
        InventoryService inventory,
        IProductRepository products,
        IAdoInventoryRepository ado)
    {
        _inventory = inventory;
        _products = products;
        _ado = ado;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] TransactionFilterViewModel filter, CancellationToken ct)
    {
        await _inventory.GetTransactionsPagedAsync(filter, ct);
        var products = await _products.GetAllActiveAsync(ct);
        filter.Products = products
            .Select(p => new SelectListItem($"{p.SKU} — {p.Name}", p.Id.ToString(), filter.ProductId == p.Id))
            .ToList();

        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? productId = null, TransactionType? type = null, CancellationToken ct = default)
    {
        var model = new TransactionCreateViewModel
        {
            ProductId = productId ?? 0,
            Type = type ?? TransactionType.StockIn
        };
        await PopulateProductsAsync(model, ct);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(TransactionCreateViewModel model, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        // Only Managers and Admins can perform arbitrary inventory adjustments
        if (model.Type == TransactionType.Adjustment && !User.IsInRole("Admin") && !User.IsInRole("Manager"))
        {
            ModelState.AddModelError(nameof(model.Type), "Only Managers and Admins can record stock adjustments.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateProductsAsync(model, ct);
            return View(model);
        }

        var result = await _inventory.RecordStockMovementAsync(
            model.ProductId,
            userId,
            model.Type,
            model.Quantity,
            model.IsPositiveAdjustment,
            model.Notes,
            ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Transaction could not be completed.");
            await PopulateProductsAsync(model, ct);
            return View(model);
        }

        TempData["Success"] =
            $"Transaction {result.Transaction!.ReferenceNumber} committed via ADO.NET — Stock updated from {result.Transaction.QuantityBefore} to {result.Transaction.QuantityAfter}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet, Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> ExportCsv(DateTime? fromDate, DateTime? toDate, TransactionType? type, CancellationToken ct)
    {
        var csv = await _ado.ExportTransactionsCsvAsync(fromDate, toDate, type, ct);
        var bytes = Encoding.UTF8.GetBytes(csv);
        return File(bytes, "text/csv", $"stockflow-transactions-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    private async Task PopulateProductsAsync(TransactionCreateViewModel model, CancellationToken ct)
    {
        var products = await _products.GetAllActiveAsync(ct);
        model.Products = products
            .Select(p => new SelectListItem($"{p.SKU} — {p.Name} (Qty: {p.Quantity})", p.Id.ToString(), model.ProductId == p.Id))
            .ToList();
    }
}
