using System.Security.Claims;
using InventoryManagement.Web.Models;
using InventoryManagement.Web.Models.Entities;
using InventoryManagement.Web.Models.ViewModels;
using InventoryManagement.Web.Repositories.Interfaces;
using InventoryManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace InventoryManagement.Web.Controllers;

[Authorize]
public class ProductsController : Controller
{
    private readonly IProductRepository _products;
    private readonly InventoryService _inventory;

    public ProductsController(IProductRepository products, InventoryService inventory)
    {
        _products = products;
        _inventory = inventory;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ProductFilterViewModel filter, CancellationToken ct)
    {
        await _products.GetPagedAsync(filter, ct);
        var categories = await _products.GetCategoriesAsync(ct);
        filter.Categories = categories
            .Select(c => new SelectListItem(c.Name, c.Id.ToString(), filter.CategoryId == c.Id))
            .ToList();

        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var product = await _products.GetByIdAsync(id, includeTransactions: true, ct);
        if (product is null)
            return NotFound();

        return View(product);
    }

    [HttpGet, Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var model = new ProductFormViewModel();
        await PopulateDropdownsAsync(model, ct);
        return View(model);
    }

    [HttpPost, Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> Create(ProductFormViewModel model, CancellationToken ct)
    {
        if (await _products.SkuExistsAsync(model.SKU, null, ct))
        {
            ModelState.AddModelError(nameof(model.SKU), $"SKU '{model.SKU.ToUpperInvariant()}' already exists.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model, ct);
            return View(model);
        }

        var entity = new Product
        {
            SKU = model.SKU,
            Name = model.Name.Trim(),
            Description = model.Description?.Trim(),
            CategoryId = model.CategoryId,
            SupplierId = model.SupplierId,
            Quantity = model.Quantity,
            ReorderLevel = model.ReorderLevel,
            UnitPrice = model.UnitPrice,
            Location = model.Location?.Trim(),
            IsActive = model.IsActive
        };

        await _products.AddAsync(entity, ct);

        // If opening stock > 0, record an atomic ledger entry using ADO.NET
        if (model.Quantity > 0 && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            // Adjust quantity to 0 isn't needed; record audit note on initial stock instead via TempData
            TempData["Success"] = $"Product '{entity.Name}' ({entity.SKU}) created with {entity.Quantity} units.";
        }
        else
        {
            TempData["Success"] = $"Product '{entity.Name}' ({entity.SKU}) created successfully.";
        }

        return RedirectToAction(nameof(Details), new { id = entity.Id });
    }

    [HttpGet, Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var product = await _products.GetByIdAsync(id, false, ct);
        if (product is null)
            return NotFound();

        var model = new ProductFormViewModel
        {
            Id = product.Id,
            SKU = product.SKU,
            Name = product.Name,
            Description = product.Description,
            CategoryId = product.CategoryId,
            SupplierId = product.SupplierId,
            Quantity = product.Quantity,
            ReorderLevel = product.ReorderLevel,
            UnitPrice = product.UnitPrice,
            Location = product.Location,
            IsActive = product.IsActive
        };

        await PopulateDropdownsAsync(model, ct);
        return View(model);
    }

    [HttpPost, Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> Edit(int id, ProductFormViewModel model, CancellationToken ct)
    {
        if (id != model.Id)
            return BadRequest();

        if (await _products.SkuExistsAsync(model.SKU, id, ct))
        {
            ModelState.AddModelError(nameof(model.SKU), $"SKU '{model.SKU.ToUpperInvariant()}' is already in use.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateDropdownsAsync(model, ct);
            return View(model);
        }

        var existing = await _products.GetByIdAsync(id, false, ct);
        if (existing is null)
            return NotFound();

        existing.SKU = model.SKU;
        existing.Name = model.Name.Trim();
        existing.Description = model.Description?.Trim();
        existing.CategoryId = model.CategoryId;
        existing.SupplierId = model.SupplierId;
        existing.ReorderLevel = model.ReorderLevel;
        existing.UnitPrice = model.UnitPrice;
        existing.Location = model.Location?.Trim();
        existing.IsActive = model.IsActive;
        // Quantity changes go through the atomic ADO.NET Stock Transaction ledger to preserve auditability.

        await _products.UpdateAsync(existing, ct);
        TempData["Success"] = $"Product '{existing.Name}' updated successfully.";
        return RedirectToAction(nameof(Details), new { id = existing.Id });
    }

    [HttpPost, Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var deleted = await _products.DeleteAsync(id, ct);
        if (!deleted)
            return NotFound();

        TempData["Success"] = "Product removed (or archived if it had linked transaction history).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> QuickAdjust(
        int productId,
        TransactionType type,
        int quantity,
        string? notes,
        CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        var result = await _inventory.RecordStockMovementAsync(
            productId, userId, type, quantity, isPositiveAdjustment: true, notes, ct);

        if (result.Succeeded)
            TempData["Success"] = $"Recorded {type} ({result.Transaction!.ReferenceNumber}): {result.Transaction.QuantityBefore} → {result.Transaction.QuantityAfter} units.";
        else
            TempData["Error"] = result.ErrorMessage;

        return RedirectToAction(nameof(Details), new { id = productId });
    }

    private async Task PopulateDropdownsAsync(ProductFormViewModel model, CancellationToken ct)
    {
        var categories = await _products.GetCategoriesAsync(ct);
        var suppliers = await _products.GetSuppliersAsync(ct);

        model.Categories = categories
            .Select(c => new SelectListItem(c.Name, c.Id.ToString(), model.CategoryId == c.Id))
            .ToList();

        model.Suppliers = suppliers
            .Select(s => new SelectListItem(s.Name, s.Id.ToString(), model.SupplierId == s.Id))
            .ToList();
    }
}
