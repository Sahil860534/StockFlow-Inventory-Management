using System.ComponentModel.DataAnnotations;

namespace InventoryManagement.Web.Models.Entities;

public class StockTransaction
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string ReferenceNumber { get; set; } = string.Empty;

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int UserId { get; set; }
    public User? User { get; set; }

    public TransactionType Type { get; set; }

    /// <summary>
    /// Signed change applied to Product.Quantity (+ for StockIn, - for StockOut, +/- for Adjustment).
    /// </summary>
    public int QuantityChanged { get; set; }

    public int QuantityBefore { get; set; }

    public int QuantityAfter { get; set; }

    public decimal UnitPriceAtTime { get; set; }

    [MaxLength(400)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
