using InventoryManagement.Web.Models.Entities;

namespace InventoryManagement.Web.Models.ViewModels;

public class DashboardSummaryDto
{
    public int TotalProducts { get; set; }
    public int ActiveProducts { get; set; }
    public int TotalUnitsInStock { get; set; }
    public int LowStockCount { get; set; }
    public int OutOfStockCount { get; set; }
    public decimal TotalInventoryValue { get; set; }
    public int TransactionsLast30Days { get; set; }
    public int UnitsInLast30Days { get; set; }
    public int UnitsOutLast30Days { get; set; }
}

public class LowStockItemDto
{
    public int ProductId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int ReorderLevel { get; set; }
    public decimal UnitPrice { get; set; }
}

public class CategoryValuationDto
{
    public string CategoryName { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public int TotalUnits { get; set; }
    public decimal TotalValue { get; set; }
}

public class MonthlyMovementDto
{
    public string Month { get; set; } = string.Empty;
    public int StockInUnits { get; set; }
    public int StockOutUnits { get; set; }
    public int TransactionCount { get; set; }
}

public class TopMovedProductDto
{
    public int ProductId { get; set; }
    public string SKU { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int TotalMovedUnits { get; set; }
    public int TransactionCount { get; set; }
}

public class DashboardViewModel
{
    public DashboardSummaryDto Summary { get; set; } = new();
    public List<LowStockItemDto> LowStockItems { get; set; } = new();
    public List<CategoryValuationDto> CategoryValuations { get; set; } = new();
    public List<MonthlyMovementDto> MonthlyMovements { get; set; } = new();
    public List<StockTransaction> RecentTransactions { get; set; } = new();
}
