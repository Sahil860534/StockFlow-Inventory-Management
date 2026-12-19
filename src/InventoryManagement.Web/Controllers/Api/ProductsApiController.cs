using System.ComponentModel.DataAnnotations;
using InventoryManagement.Web.Models.Entities;
using InventoryManagement.Web.Models.ViewModels;
using InventoryManagement.Web.Repositories.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagement.Web.Controllers.Api;

[ApiController]
[Route("api/products")]
[Authorize]
[IgnoreAntiforgeryToken]
public class ProductsApiController : ControllerBase
{
    private readonly IProductRepository _products;

    public ProductsApiController(IProductRepository products)
    {
        _products = products;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] int? categoryId, [FromQuery] string? stockStatus, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var result = await _products.GetPagedAsync(new ProductFilterViewModel
        {
            Search = search,
            CategoryId = categoryId,
            StockStatus = stockStatus,
            Page = page,
            PageSize = Math.Clamp(pageSize, 1, 100)
        }, ct);

        return Ok(new
        {
            result.Page,
            result.PageSize,
            result.TotalItems,
            result.TotalPages,
            Items = result.Products.Select(p => new
            {
                p.Id,
                p.SKU,
                p.Name,
                p.Description,
                Category = p.Category?.Name,
                Supplier = p.Supplier?.Name,
                p.Quantity,
                p.ReorderLevel,
                p.UnitPrice,
                p.Location,
                p.IsActive,
                p.IsLowStock,
                p.StockValue
            })
        });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var p = await _products.GetByIdAsync(id, false, ct);
        if (p is null) return NotFound();

        return Ok(new
        {
            p.Id,
            p.SKU,
            p.Name,
            p.Description,
            p.CategoryId,
            Category = p.Category?.Name,
            p.SupplierId,
            Supplier = p.Supplier?.Name,
            p.Quantity,
            p.ReorderLevel,
            p.UnitPrice,
            p.Location,
            p.IsActive,
            p.IsLowStock,
            p.StockValue,
            p.UpdatedAt
        });
    }

    [HttpPost, Authorize(Policy = "RequireManagerOrAdmin")]
    public async Task<IActionResult> Create([FromBody] CreateProductRequest request, CancellationToken ct)
    {
        if (await _products.SkuExistsAsync(request.SKU, null, ct))
            return Conflict(new ProblemDetails { Title = "Duplicate SKU", Detail = $"SKU '{request.SKU}' already exists." });

        var entity = await _products.AddAsync(new Product
        {
            SKU = request.SKU,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            CategoryId = request.CategoryId,
            SupplierId = request.SupplierId,
            Quantity = request.Quantity,
            ReorderLevel = request.ReorderLevel,
            UnitPrice = request.UnitPrice,
            Location = request.Location?.Trim(),
            IsActive = true
        }, ct);

        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, new { entity.Id, entity.SKU, entity.Name });
    }

    [HttpDelete("{id:int}"), Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var deleted = await _products.DeleteAsync(id, ct);
        return deleted ? NoContent() : NotFound();
    }

    public sealed class CreateProductRequest
    {
        [Required, MaxLength(40)] public string SKU { get; set; } = string.Empty;
        [Required, MaxLength(160)] public string Name { get; set; } = string.Empty;
        [MaxLength(500)] public string? Description { get; set; }
        [Required] public int CategoryId { get; set; }
        public int? SupplierId { get; set; }
        [Range(0, 1000000)] public int Quantity { get; set; }
        [Range(0, 100000)] public int ReorderLevel { get; set; } = 10;
        [Range(0.01, 9999999.99)] public decimal UnitPrice { get; set; }
        [MaxLength(60)] public string? Location { get; set; }
    }
}
