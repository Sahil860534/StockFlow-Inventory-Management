using System.ComponentModel.DataAnnotations;
using InventoryManagement.Web.Models.Entities;

namespace InventoryManagement.Web.Models.ViewModels;

public class CreateUserViewModel
{
    [Required, MaxLength(120)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(180)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required]
    public UserRole Role { get; set; } = UserRole.Staff;
}

public class SystemStatusViewModel
{
    public string DatabaseProvider { get; set; } = string.Empty;
    public List<string> AppliedMigrations { get; set; } = new();
    public List<string> PendingMigrations { get; set; } = new();
    public int UsersCount { get; set; }
    public int ProductsCount { get; set; }
    public int CategoriesCount { get; set; }
    public int SuppliersCount { get; set; }
    public int TransactionsCount { get; set; }
    public int AuditLogsCount { get; set; }
    public List<string> MiddlewarePipeline { get; set; } = new();
}

public class ReportsViewModel
{
    public DashboardSummaryDto Summary { get; set; } = new();
    public List<CategoryValuationDto> CategoryValuations { get; set; } = new();
    public List<MonthlyMovementDto> MonthlyMovements { get; set; } = new();
    public List<TopMovedProductDto> TopMovedProducts { get; set; } = new();
    public List<LowStockItemDto> LowStockItems { get; set; } = new();
}

public class AuditLogListViewModel
{
    public string? MethodFilter { get; set; }
    public List<AuditLog> Logs { get; set; } = new();
}
