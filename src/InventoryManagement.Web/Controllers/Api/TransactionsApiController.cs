using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using InventoryManagement.Web.Models;
using InventoryManagement.Web.Models.ViewModels;
using InventoryManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagement.Web.Controllers.Api;

[ApiController]
[Route("api/transactions")]
[Authorize]
[IgnoreAntiforgeryToken]
public class TransactionsApiController : ControllerBase
{
    private readonly InventoryService _inventory;

    public TransactionsApiController(InventoryService inventory)
    {
        _inventory = inventory;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] TransactionType? type, [FromQuery] int? productId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await _inventory.GetTransactionsPagedAsync(new TransactionFilterViewModel
        {
            Type = type,
            ProductId = productId,
            Page = page,
            PageSize = Math.Clamp(pageSize, 1, 100)
        }, ct);

        return Ok(new
        {
            result.Page,
            result.PageSize,
            result.TotalItems,
            result.TotalPages,
            Items = result.Transactions.Select(t => new
            {
                t.Id,
                t.ReferenceNumber,
                t.ProductId,
                SKU = t.Product?.SKU,
                ProductName = t.Product?.Name,
                Type = t.Type.ToString(),
                t.QuantityChanged,
                t.QuantityBefore,
                t.QuantityAfter,
                t.UnitPriceAtTime,
                PerformedBy = t.User?.FullName,
                t.Notes,
                t.CreatedAt
            })
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTransactionRequest request, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        if (request.Type == TransactionType.Adjustment && !User.IsInRole("Admin") && !User.IsInRole("Manager"))
            return Forbid();

        var result = await _inventory.RecordStockMovementAsync(
            request.ProductId,
            userId,
            request.Type,
            request.Quantity,
            request.IsPositiveAdjustment,
            request.Notes,
            ct);

        if (!result.Succeeded)
            return BadRequest(new ProblemDetails { Title = "Stock transaction rejected", Detail = result.ErrorMessage });

        var tx = result.Transaction!;
        return Created($"/api/transactions/{tx.Id}", new
        {
            tx.Id,
            tx.ReferenceNumber,
            tx.ProductId,
            Type = tx.Type.ToString(),
            tx.QuantityChanged,
            tx.QuantityBefore,
            tx.QuantityAfter,
            tx.CreatedAt
        });
    }

    public sealed class CreateTransactionRequest
    {
        [Required] public int ProductId { get; set; }
        [Required] public TransactionType Type { get; set; }
        [Range(1, 100000)] public int Quantity { get; set; }
        public bool IsPositiveAdjustment { get; set; } = true;
        [MaxLength(400)] public string? Notes { get; set; }
    }
}
