using InventoryManagement.Web.Models;
using InventoryManagement.Web.Models.ViewModels;

namespace InventoryManagement.Web.Repositories.Interfaces;

/// <summary>
/// Direct ADO.NET data-access layer using Microsoft.Data.Sqlite with parameterized SQL,
/// explicit database transactions, and high-throughput DataReader aggregations.
/// </summary>
public interface IAdoInventoryRepository
{
    Task<TransactionResult> ExecuteStockTransactionAsync(
        int productId,
        int userId,
        TransactionType type,
        int quantityDelta,
        string? notes,
        CancellationToken ct = default);

    Task<DashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken ct = default);
    Task<List<LowStockItemDto>> GetLowStockProductsAsync(int limit = 10, CancellationToken ct = default);
    Task<List<CategoryValuationDto>> GetCategoryValuationsAsync(CancellationToken ct = default);
    Task<List<MonthlyMovementDto>> GetMonthlyMovementsAsync(int months = 6, CancellationToken ct = default);
    Task<List<TopMovedProductDto>> GetTopMovedProductsAsync(int limit = 8, CancellationToken ct = default);
    Task<string> ExportTransactionsCsvAsync(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        TransactionType? type = null,
        CancellationToken ct = default);
}
