using System.ComponentModel.DataAnnotations;
using InventoryManagement.Web.Models.Entities;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace InventoryManagement.Web.Models.ViewModels;

public class ProductFilterViewModel
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public string? StockStatus { get; set; } // all, low, out, ok
    public bool IncludeInactive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 12;
    public int TotalItems { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling((double)TotalItems / PageSize));
    public List<Product> Products { get; set; } = new();
    public List<SelectListItem> Categories { get; set; } = new();
}

public class ProductFormViewModel
{
    public int? Id { get; set; }

    [Required, MaxLength(40)]
    [Display(Name = "SKU")]
    public string SKU { get; set; } = string.Empty;

    [Required, MaxLength(160)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [Required]
    [Display(Name = "Category")]
    public int CategoryId { get; set; }

    [Display(Name = "Supplier")]
    public int? SupplierId { get; set; }

    [Range(0, 1000000)]
    [Display(Name = "Current Stock Quantity")]
    public int Quantity { get; set; }

    [Range(0, 100000)]
    [Display(Name = "Reorder Threshold")]
    public int ReorderLevel { get; set; } = 10;

    [Range(0.01, 9999999.99, ErrorMessage = "Unit price must be greater than zero.")]
    [Display(Name = "Unit Price ($)")]
    public decimal UnitPrice { get; set; }

    [MaxLength(60)]
    [Display(Name = "Warehouse Location")]
    public string? Location { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public List<SelectListItem> Categories { get; set; } = new();
    public List<SelectListItem> Suppliers { get; set; } = new();
}
