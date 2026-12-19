using InventoryManagement.Web.Data;
using InventoryManagement.Web.Models;
using InventoryManagement.Web.Models.Entities;
using InventoryManagement.Web.Models.ViewModels;
using InventoryManagement.Web.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Web.Services;

public class InventoryService
{
    private readonly AppDbContext _db;
    private readonly IProductRepository _products;
    private readonly IAdoInventoryRepository _ado;

    public InventoryService(AppDbContext db, IProductRepository products, IAdoInventoryRepository ado)
    {
        _db = db;
        _products = products;
        _ado = ado;
    }

    public async Task<DashboardViewModel> BuildDashboardAsync(CancellationToken ct = default)
    {
        var summary = await _ado.GetDashboardSummaryAsync(ct);
        var lowStock = await _ado.GetLowStockProductsAsync(8, ct);
        var valuations = await _ado.GetCategoryValuationsAsync(ct);
        var monthly = await _ado.GetMonthlyMovementsAsync(6, ct);

        var recentTx = await _db.StockTransactions
            .AsNoTracking()
            .Include(t => t.Product)
            .Include(t => t.User)
            .OrderByDescending(t => t.CreatedAt)
            .Take(8)
            .ToListAsync(ct);

        return new DashboardViewModel
        {
            Summary = summary,
            LowStockItems = lowStock,
            CategoryValuations = valuations,
            MonthlyMovements = monthly,
            RecentTransactions = recentTx
        };
    }

    public async Task<ReportsViewModel> BuildReportsAsync(CancellationToken ct = default)
    {
        return new ReportsViewModel
        {
            Summary = await _ado.GetDashboardSummaryAsync(ct),
            CategoryValuations = await _ado.GetCategoryValuationsAsync(ct),
            MonthlyMovements = await _ado.GetMonthlyMovementsAsync(6, ct),
            TopMovedProducts = await _ado.GetTopMovedProductsAsync(8, ct),
            LowStockItems = await _ado.GetLowStockProductsAsync(15, ct)
        };
    }

    public Task<TransactionResult> RecordStockMovementAsync(
        int productId,
        int userId,
        TransactionType type,
        int quantity,
        bool isPositiveAdjustment,
        string? notes,
        CancellationToken ct = default)
    {
        if (quantity <= 0)
            return Task.FromResult(TransactionResult.Fail("Quantity must be a positive whole number."));

        var delta = type switch
        {
            TransactionType.StockIn => quantity,
            TransactionType.StockOut => -quantity,
            TransactionType.Adjustment => isPositiveAdjustment ? quantity : -quantity,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        return _ado.ExecuteStockTransactionAsync(productId, userId, type, delta, notes, ct);
    }

    public async Task<TransactionFilterViewModel> GetTransactionsPagedAsync(TransactionFilterViewModel filter, CancellationToken ct = default)
    {
        var query = _db.StockTransactions
            .AsNoTracking()
            .Include(t => t.Product)
            .Include(t => t.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLower();
            query = query.Where(t =>
                t.ReferenceNumber.ToLower().Contains(term) ||
                (t.Product != null && (t.Product.Name.ToLower().Contains(term) || t.Product.SKU.ToLower().Contains(term))) ||
                (t.Notes != null && t.Notes.ToLower().Contains(term)) ||
                (t.User != null && t.User.FullName.ToLower().Contains(term)));
        }

        if (filter.Type.HasValue)
            query = query.Where(t => t.Type == filter.Type.Value);

        if (filter.ProductId.HasValue)
            query = query.Where(t => t.ProductId == filter.ProductId.Value);

        if (filter.FromDate.HasValue)
            query = query.Where(t => t.CreatedAt >= filter.FromDate.Value.Date);

        if (filter.ToDate.HasValue)
            query = query.Where(t => t.CreatedAt < filter.ToDate.Value.Date.AddDays(1));

        filter.TotalItems = await query.CountAsync(ct);
        filter.Page = Math.Clamp(filter.Page, 1, filter.TotalPages);

        filter.Transactions = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(ct);

        return filter;
    }

    public Task<ProductFilterViewModel> GetProductsPagedAsync(ProductFilterViewModel filter, CancellationToken ct = default)
        => _products.GetPagedAsync(filter, ct);
}
