using InventoryManagement.Web.Models.Entities;
using InventoryManagement.Web.Models.ViewModels;

namespace InventoryManagement.Web.Repositories.Interfaces;

public interface IProductRepository
{
    Task<ProductFilterViewModel> GetPagedAsync(ProductFilterViewModel filter, CancellationToken ct = default);
    Task<Product?> GetByIdAsync(int id, bool includeTransactions = false, CancellationToken ct = default);
    Task<Product?> GetBySkuAsync(string sku, CancellationToken ct = default);
    Task<List<Product>> GetAllActiveAsync(CancellationToken ct = default);
    Task<Product> AddAsync(Product product, CancellationToken ct = default);
    Task UpdateAsync(Product product, CancellationToken ct = default);
    Task<bool> DeleteAsync(int id, CancellationToken ct = default);
    Task<bool> ToggleActiveAsync(int id, CancellationToken ct = default);
    Task<bool> SkuExistsAsync(string sku, int? excludeProductId = null, CancellationToken ct = default);
    Task<List<Category>> GetCategoriesAsync(CancellationToken ct = default);
    Task<List<Supplier>> GetSuppliersAsync(CancellationToken ct = default);
}
