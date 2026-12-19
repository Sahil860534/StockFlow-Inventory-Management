using InventoryManagement.Web.Data;
using InventoryManagement.Web.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Web.Controllers;

[Authorize(Policy = "RequireManagerOrAdmin")]
public class SuppliersController : Controller
{
    private readonly AppDbContext _db;

    public SuppliersController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var suppliers = await _db.Suppliers
            .AsNoTracking()
            .Include(s => s.Products)
            .OrderBy(s => s.Name)
            .ToListAsync(ct);

        return View(suppliers);
    }

    [HttpPost]
    public async Task<IActionResult> Create(string name, string? contactEmail, string? phone, string? address, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = "Supplier name is required.";
            return RedirectToAction(nameof(Index));
        }

        var trimmed = name.Trim();
        if (await _db.Suppliers.AnyAsync(s => s.Name.ToLower() == trimmed.ToLower(), ct))
        {
            TempData["Error"] = $"Supplier '{trimmed}' already exists.";
            return RedirectToAction(nameof(Index));
        }

        _db.Suppliers.Add(new Supplier
        {
            Name = trimmed,
            ContactEmail = contactEmail?.Trim(),
            Phone = phone?.Trim(),
            Address = address?.Trim(),
            IsActive = true
        });
        await _db.SaveChangesAsync(ct);
        TempData["Success"] = $"Supplier '{trimmed}' added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> ToggleActive(int id, CancellationToken ct)
    {
        var supplier = await _db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (supplier is null)
            return NotFound();

        supplier.IsActive = !supplier.IsActive;
        await _db.SaveChangesAsync(ct);
        TempData["Success"] = $"Supplier '{supplier.Name}' marked {(supplier.IsActive ? "Active" : "Inactive")}.";
        return RedirectToAction(nameof(Index));
    }
}
