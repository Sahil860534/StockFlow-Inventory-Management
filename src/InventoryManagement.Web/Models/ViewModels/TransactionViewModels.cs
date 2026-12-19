using System.ComponentModel.DataAnnotations;
using InventoryManagement.Web.Models.Entities;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace InventoryManagement.Web.Models.ViewModels;

public class TransactionCreateViewModel
{
    [Required]
    [Display(Name = "Product")]
    public int ProductId { get; set; }

    [Required]
    [Display(Name = "Movement Type")]
    public TransactionType Type { get; set; } = TransactionType.StockIn;

    [Required]
    [Range(1, 100000, ErrorMessage = "Quantity must be at least 1.")]
    public int Quantity { get; set; } = 1;

    /// <summary>
    /// Used only for Adjustment type: true = add, false = subtract.
    /// </summary>
    public bool IsPositiveAdjustment { get; set; } = true;

    [MaxLength(400)]
    public string? Notes { get; set; }

    public List<SelectListItem> Products { get; set; } = new();
}

public class TransactionFilterViewModel
{
    public string? Search { get; set; }
    public TransactionType? Type { get; set; }
    public int? ProductId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 15;
    public int TotalItems { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling((double)TotalItems / PageSize));
    public List<StockTransaction> Transactions { get; set; } = new();
    public List<SelectListItem> Products { get; set; } = new();
}

public class TransactionResult
{
    public bool Succeeded { get; init; }
    public string? ErrorMessage { get; init; }
    public StockTransaction? Transaction { get; init; }

    public static TransactionResult Ok(StockTransaction tx) => new() { Succeeded = true, Transaction = tx };
    public static TransactionResult Fail(string error) => new() { Succeeded = false, ErrorMessage = error };
}
