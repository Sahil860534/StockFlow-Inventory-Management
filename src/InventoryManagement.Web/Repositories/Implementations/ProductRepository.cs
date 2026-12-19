using InventoryManagement.Web.Data;
using InventoryManagement.Web.Models.Entities;
using InventoryManagement.Web.Models.ViewModels;
using InventoryManagement.Web.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Web.Repositories.Implementations;

/// <summary>
/// Entity Framework Core repository handling reliable CRUD operations, eager loading,
/// LINQ filtering, pagination, and relational integrity.
/// </summary>
public class ProductRepository : IProductRepository
{
    private readonly AppDbContext _db;

    public ProductRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ProductFilterViewModel> GetPagedAsync(ProductFilterViewModel filter, CancellationToken ct = default)
    {
        var query = _db.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .AsQueryable();

        if (!filter.IncludeInactive)
        {
            query = query.Where(p => p.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(term) ||
                p.SKU.ToLower().Contains(term) ||
                (p.Location != null && p.Location.ToLower().Contains(term)) ||
                (p.Category != null && p.Category.Name.ToLower().Contains(term)));
        }

        if (filter.CategoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == filter.CategoryId.Value);
        }

        query = filter.StockStatus?.ToLowerInvariant() switch
        {
            "out" => query.Where(p => p.Quantity == 0),
            "low" => query.Where(p => p.Quantity > 0 && p.Quantity <= p.ReorderLevel),
            "ok" => query.Where(p => p.Quantity > p.ReorderLevel),
            _ => query
        };

        filter.TotalItems = await query.CountAsync(ct);
        filter.Page = Math.Clamp(filter.Page, 1, filter.TotalPages);

        filter.Products = await query
            .OrderBy(p => p.Name)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(ct);

        return filter;
    }

    public async Task<Product?> GetByIdAsync(int id, bool includeTransactions = false, CancellationToken ct = default)
    {
        var query = _db.Products
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .AsQueryable();

        if (includeTransactions)
        {
            query = query
                .Include(p => p.Transactions.OrderByDescending(t => t.CreatedAt).Take(25))
                .ThenInclude(t => t.User);
        }

        return await query.FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public async Task<Product?> GetBySkuAsync(string sku, CancellationToken ct = default)
    {
        var normalized = sku.Trim().ToUpperInvariant();
        return await _db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.SKU == normalized, ct);
    }

    public async Task<List<Product>> GetAllActiveAsync(CancellationToken ct = default)
    {
        return await _db.Products
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .ToListAsync(ct);
    }

    public async Task<Product> AddAsync(Product product, CancellationToken ct = default)
    {
        product.SKU = product.SKU.Trim().ToUpperInvariant();
        product.CreatedAt = DateTime.UtcNow;
        product.UpdatedAt = DateTime.UtcNow;

        _db.Products.Add(product);
        await _db.SaveChangesAsync(ct);
        return product;
    }

    public async Task UpdateAsync(Product product, CancellationToken ct = default)
    {
        product.SKU = product.SKU.Trim().ToUpperInvariant();
        product.UpdatedAt = DateTime.UtcNow;

        _db.Products.Update(product);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
    {
        var product = await _db.Products
            .Include(p => p.Transactions)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (product is null)
            return false;

        if (product.Transactions.Count > 0)
        {
            // Soft-delete preserves immutable transaction ledger history.
            product.IsActive = false;
            product.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            _db.Products.Remove(product);
        }

        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> ToggleActiveAsync(int id, CancellationToken ct = default)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            return false;

        product.IsActive = !product.IsActive;
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> SkuExistsAsync(string sku, int? excludeProductId = null, CancellationToken ct = default)
    {
        var normalized = sku.Trim().ToUpperInvariant();
        return await _db.Products.AnyAsync(
            p => p.SKU == normalized && (!excludeProductId.HasValue || p.Id != excludeProductId.Value),
            ct);
    }

    public async Task<List<Category>> GetCategoriesAsync(CancellationToken ct = default)
    {
        return await _db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct);
    }

    public async Task<List<Supplier>> GetSuppliersAsync(CancellationToken ct = default)
    {
        return await _db.Suppliers.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync(ct);
    }
}
