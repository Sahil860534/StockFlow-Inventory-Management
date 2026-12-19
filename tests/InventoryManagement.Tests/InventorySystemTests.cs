using System.Net;
using InventoryManagement.Web.Data;
using InventoryManagement.Web.Models;
using InventoryManagement.Web.Models.Entities;
using InventoryManagement.Web.Repositories.Implementations;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace InventoryManagement.Tests;

public class InventorySystemTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"stockflow-test-{Guid.NewGuid():N}.db");
    private string ConnectionString => $"Data Source={_dbPath}";

    private AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(ConnectionString)
            .Options;
        return new AppDbContext(options);
    }

    private AdoInventoryRepository CreateAdoRepository()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = ConnectionString
            })
            .Build();
        return new AdoInventoryRepository(config, NullLogger<AdoInventoryRepository>.Instance);
    }

    public async Task InitializeAsync()
    {
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();

        var cat = new Category { Name = "Electronics" };
        var user = new User { FullName = "Test Admin", Email = "test@local", PasswordHash = "hash", Role = UserRole.Admin };
        db.Categories.Add(cat);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.Products.Add(new Product
        {
            SKU = "TST-100",
            Name = "Test Keyboard",
            CategoryId = cat.Id,
            Quantity = 10,
            ReorderLevel = 5,
            UnitPrice = 100.00m
        });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { /* ignore locked temp file */ }
        }
        return Task.CompletedTask;
    }

    [Fact]
    public async Task EfCore_ProductCrud_EnforcesUniqueSku()
    {
        await using var db = CreateDbContext();
        var repo = new ProductRepository(db);
        var cat = await db.Categories.FirstAsync();

        var created = await repo.AddAsync(new Product
        {
            SKU = "uniq-999",
            Name = "USB-C Hub",
            CategoryId = cat.Id,
            Quantity = 25,
            ReorderLevel = 5,
            UnitPrice = 49.50m
        });

        Assert.Equal("UNIQ-999", created.SKU);
        Assert.True(await repo.SkuExistsAsync("uniq-999"));

        // Duplicate SKU must fail at database constraint level
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            repo.AddAsync(new Product
            {
                SKU = "UNIQ-999",
                Name = "Duplicate Hub",
                CategoryId = cat.Id,
                Quantity = 1,
                UnitPrice = 10m
            }));
    }

    [Fact]
    public async Task AdoNet_StockIn_UpdatesBalanceAndWritesLedger()
    {
        await using var db = CreateDbContext();
        var product = await db.Products.FirstAsync();
        var user = await db.Users.FirstAsync();
        var ado = CreateAdoRepository();

        var result = await ado.ExecuteStockTransactionAsync(product.Id, user.Id, TransactionType.StockIn, 15, "PO-42");

        Assert.True(result.Succeeded);
        Assert.Equal(10, result.Transaction!.QuantityBefore);
        Assert.Equal(25, result.Transaction.QuantityAfter);
        Assert.Equal(15, result.Transaction.QuantityChanged);

        await db.Entry(product).ReloadAsync();
        Assert.Equal(25, product.Quantity);
    }

    [Fact]
    public async Task AdoNet_StockOut_RejectsNegativeBalanceAndRollsBack()
    {
        await using var db = CreateDbContext();
        var product = await db.Products.FirstAsync();
        var user = await db.Users.FirstAsync();
        var ado = CreateAdoRepository();

        var txCountBefore = await db.StockTransactions.CountAsync();
        var result = await ado.ExecuteStockTransactionAsync(product.Id, user.Id, TransactionType.StockOut, -50, "Too large");

        Assert.False(result.Succeeded);
        Assert.Contains("Insufficient stock", result.ErrorMessage);

        await db.Entry(product).ReloadAsync();
        Assert.Equal(10, product.Quantity);
        Assert.Equal(txCountBefore, await db.StockTransactions.CountAsync());
    }

    [Fact]
    public async Task AdoNet_DashboardSummaryAndCsv_NeutralizesFormulaInjection()
    {
        await using var db = CreateDbContext();
        var product = await db.Products.FirstAsync();
        var user = await db.Users.FirstAsync();
        var ado = CreateAdoRepository();

        await ado.ExecuteStockTransactionAsync(product.Id, user.Id, TransactionType.StockIn, 2, "=SUM(A1:A2)");

        var summary = await ado.GetDashboardSummaryAsync();
        Assert.Equal(1, summary.ActiveProducts);
        Assert.Equal(12, summary.TotalUnitsInStock);
        Assert.Equal(1200m, summary.TotalInventoryValue);

        var csv = await ado.ExportTransactionsCsvAsync();
        Assert.Contains("'=SUM(A1:A2)", csv);
    }

    [Fact]
    public async Task MiddlewarePipeline_SetsSecurityHeaders_AndProtectsApiAndMvc()
    {
        await using var factory = new WebApplicationFactory<Program>();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // Unauthenticated API request returns 401 (not HTML redirect)
        var apiResp = await client.GetAsync("/api/products");
        Assert.Equal(HttpStatusCode.Unauthorized, apiResp.StatusCode);
        Assert.True(apiResp.Headers.Contains("X-Correlation-ID"));
        Assert.True(apiResp.Headers.Contains("X-Response-Time-Ms"));
        Assert.Equal("nosniff", apiResp.Headers.GetValues("X-Content-Type-Options").First());
        Assert.Equal("DENY", apiResp.Headers.GetValues("X-Frame-Options").First());
        Assert.True(apiResp.Headers.Contains("Content-Security-Policy"));

        // Unauthenticated MVC request redirects to /Account/Login
        var mvcResp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, mvcResp.StatusCode);
        Assert.Contains("/Account/Login", mvcResp.Headers.Location?.ToString());

        // Login page renders cleanly
        var loginResp = await client.GetAsync("/Account/Login");
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        var html = await loginResp.Content.ReadAsStringAsync();
        Assert.Contains("StockFlow Control Tower", html);
        Assert.Contains("Sahil Rane", html);
    }
}
