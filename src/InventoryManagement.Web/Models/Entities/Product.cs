using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryManagement.Web.Models.Entities;

public class Product
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string SKU { get; set; } = string.Empty;

    [Required, MaxLength(160)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    [Range(0, int.MaxValue)]
    public int Quantity { get; set; }

    [Range(0, int.MaxValue)]
    public int ReorderLevel { get; set; } = 10;

    [Range(0, 9999999.99)]
    public decimal UnitPrice { get; set; }

    [MaxLength(60)]
    public string? Location { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<StockTransaction> Transactions { get; set; } = new List<StockTransaction>();

    [NotMapped]
    public bool IsLowStock => IsActive && Quantity <= ReorderLevel;

    [NotMapped]
    public decimal StockValue => Quantity * UnitPrice;
}
