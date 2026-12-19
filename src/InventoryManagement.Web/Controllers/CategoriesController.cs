using InventoryManagement.Web.Data;
using InventoryManagement.Web.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Web.Controllers;

[Authorize(Policy = "RequireManagerOrAdmin")]
public class CategoriesController : Controller
{
    private readonly AppDbContext _db;

    public CategoriesController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var categories = await _db.Categories
            .AsNoTracking()
            .Include(c => c.Products)
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

        return View(categories);
    }

    [HttpPost]
    public async Task<IActionResult> Create(string name, string? description, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = "Category name is required.";
            return RedirectToAction(nameof(Index));
        }

        var trimmed = name.Trim();
        if (await _db.Categories.AnyAsync(c => c.Name.ToLower() == trimmed.ToLower(), ct))
        {
            TempData["Error"] = $"Category '{trimmed}' already exists.";
            return RedirectToAction(nameof(Index));
        }

        _db.Categories.Add(new Category { Name = trimmed, Description = description?.Trim() });
        await _db.SaveChangesAsync(ct);
        TempData["Success"] = $"Category '{trimmed}' created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var cat = await _db.Categories.Include(c => c.Products).FirstOrDefaultAsync(c => c.Id == id, ct);
        if (cat is null)
            return NotFound();

        if (cat.Products.Count > 0)
        {
            TempData["Error"] = $"Cannot delete '{cat.Name}' because {cat.Products.Count} product(s) still reference it.";
            return RedirectToAction(nameof(Index));
        }

        _db.Categories.Remove(cat);
        await _db.SaveChangesAsync(ct);
        TempData["Success"] = $"Category '{cat.Name}' deleted.";
        return RedirectToAction(nameof(Index));
    }
}
