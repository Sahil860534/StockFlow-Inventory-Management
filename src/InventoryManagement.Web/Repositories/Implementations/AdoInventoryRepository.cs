using System.Globalization;
using System.Text;
using InventoryManagement.Web.Models;
using InventoryManagement.Web.Models.Entities;
using InventoryManagement.Web.Models.ViewModels;
using InventoryManagement.Web.Repositories.Interfaces;
using Microsoft.Data.Sqlite;

namespace InventoryManagement.Web.Repositories.Implementations;

/// <summary>
/// Pure ADO.NET repository (Microsoft.Data.Sqlite) for atomic stock movement transactions,
/// SQL aggregation reports, and high-throughput streaming CSV exports.
/// Every query strictly uses parameterized commands to prevent SQL injection.
/// </summary>
public class AdoInventoryRepository : IAdoInventoryRepository
{
    private const string SqliteDateFormat = "yyyy-MM-dd HH:mm:ss.fffffff";

    private static string FormatUtcForSqlite(DateTime dt)
        => dt.ToUniversalTime().ToString(SqliteDateFormat, CultureInfo.InvariantCulture);

    private readonly string _connectionString;
    private readonly ILogger<AdoInventoryRepository> _logger;

    public AdoInventoryRepository(IConfiguration configuration, ILogger<AdoInventoryRepository> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
        _logger = logger;
    }

    private async Task<SqliteConnection> OpenConnectionAsync(CancellationToken ct)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(ct);

        await using var pragmaCmd = connection.CreateCommand();
        pragmaCmd.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        await pragmaCmd.ExecuteNonQueryAsync(ct);

        return connection;
    }

    public async Task<TransactionResult> ExecuteStockTransactionAsync(
        int productId,
        int userId,
        TransactionType type,
        int quantityDelta,
        string? notes,
        CancellationToken ct = default)
    {
        if (quantityDelta == 0)
        {
            return TransactionResult.Fail("Quantity change cannot be zero.");
        }

        await using var connection = await OpenConnectionAsync(ct);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(ct);

        try
        {
            int currentQty;
            decimal unitPrice;
            bool isActive;
            string productName;

            // 1. Read current product state inside the transaction
            await using (var selectCmd = connection.CreateCommand())
            {
                selectCmd.Transaction = transaction;
                selectCmd.CommandText = """
                    SELECT Name, Quantity, UnitPrice, IsActive
                    FROM Products
                    WHERE Id = @ProductId
                    LIMIT 1;
                    """;
                selectCmd.Parameters.AddWithValue("@ProductId", productId);

                await using var reader = await selectCmd.ExecuteReaderAsync(ct);
                if (!await reader.ReadAsync(ct))
                {
                    await transaction.RollbackAsync(ct);
                    return TransactionResult.Fail("Selected product was not found.");
                }

                productName = reader.GetString(0);
                currentQty = reader.GetInt32(1);
                unitPrice = Convert.ToDecimal(reader.GetValue(2), CultureInfo.InvariantCulture);
                isActive = reader.GetInt32(3) == 1;
            }

            if (!isActive)
            {
                await transaction.RollbackAsync(ct);
                return TransactionResult.Fail($"Product '{productName}' is inactive and cannot accept stock movements.");
            }

            var newQty = currentQty + quantityDelta;
            if (newQty < 0)
            {
                await transaction.RollbackAsync(ct);
                return TransactionResult.Fail(
                    $"Insufficient stock for '{productName}'. Available: {currentQty}, requested change: {quantityDelta}.");
            }

            var nowUtc = DateTime.UtcNow;
            var referenceNumber = $"TXN-{nowUtc:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

            // 2. Atomic conditional update guarding against negative stock races
            await using (var updateCmd = connection.CreateCommand())
            {
                updateCmd.Transaction = transaction;
                updateCmd.CommandText = """
                    UPDATE Products
                    SET Quantity = Quantity + @Delta,
                        UpdatedAt = @UpdatedAt
                    WHERE Id = @ProductId
                      AND (Quantity + @Delta) >= 0;
                    """;
                updateCmd.Parameters.AddWithValue("@Delta", quantityDelta);
                updateCmd.Parameters.AddWithValue("@UpdatedAt", FormatUtcForSqlite(nowUtc));
                updateCmd.Parameters.AddWithValue("@ProductId", productId);

                var rowsAffected = await updateCmd.ExecuteNonQueryAsync(ct);
                if (rowsAffected != 1)
                {
                    await transaction.RollbackAsync(ct);
                    return TransactionResult.Fail("Stock update failed due to a concurrent balance change. Please retry.");
                }
            }

            // 3. Insert immutable transaction ledger entry
            long insertedId;
            await using (var insertCmd = connection.CreateCommand())
            {
                insertCmd.Transaction = transaction;
                insertCmd.CommandText = """
                    INSERT INTO StockTransactions
                        (ReferenceNumber, ProductId, UserId, Type, QuantityChanged, QuantityBefore, QuantityAfter, UnitPriceAtTime, Notes, CreatedAt)
                    VALUES
                        (@ReferenceNumber, @ProductId, @UserId, @Type, @QuantityChanged, @QuantityBefore, @QuantityAfter, @UnitPriceAtTime, @Notes, @CreatedAt);
                    SELECT last_insert_rowid();
                    """;
                insertCmd.Parameters.AddWithValue("@ReferenceNumber", referenceNumber);
                insertCmd.Parameters.AddWithValue("@ProductId", productId);
                insertCmd.Parameters.AddWithValue("@UserId", userId);
                insertCmd.Parameters.AddWithValue("@Type", type.ToString());
                insertCmd.Parameters.AddWithValue("@QuantityChanged", quantityDelta);
                insertCmd.Parameters.AddWithValue("@QuantityBefore", currentQty);
                insertCmd.Parameters.AddWithValue("@QuantityAfter", newQty);
                insertCmd.Parameters.AddWithValue("@UnitPriceAtTime", unitPrice);
                insertCmd.Parameters.AddWithValue("@Notes", (object?)notes?.Trim() ?? DBNull.Value);
                insertCmd.Parameters.AddWithValue("@CreatedAt", FormatUtcForSqlite(nowUtc));

                insertedId = (long)(await insertCmd.ExecuteScalarAsync(ct) ?? 0L);
            }

            await transaction.CommitAsync(ct);

            _logger.LogInformation(
                "ADO.NET transaction committed: {Ref} ProductId={ProductId} Type={Type} Delta={Delta} ({Before}->{After})",
                referenceNumber, productId, type, quantityDelta, currentQty, newQty);

            return TransactionResult.Ok(new StockTransaction
            {
                Id = (int)insertedId,
                ReferenceNumber = referenceNumber,
                ProductId = productId,
                UserId = userId,
                Type = type,
                QuantityChanged = quantityDelta,
                QuantityBefore = currentQty,
                QuantityAfter = newQty,
                UnitPriceAtTime = unitPrice,
                Notes = notes?.Trim(),
                CreatedAt = nowUtc
            });
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(ct);
            _logger.LogError(ex, "ADO.NET stock transaction failed for ProductId={ProductId}", productId);
            throw;
        }
    }

    public async Task<DashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken ct = default)
    {
        var summary = new DashboardSummaryDto();
        var thirtyDaysAgo = FormatUtcForSqlite(DateTime.UtcNow.AddDays(-30));

        await using var connection = await OpenConnectionAsync(ct);

        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                SELECT
                    COUNT(*) AS TotalProducts,
                    COALESCE(SUM(CASE WHEN IsActive = 1 THEN 1 ELSE 0 END), 0) AS ActiveProducts,
                    COALESCE(SUM(CASE WHEN IsActive = 1 THEN Quantity ELSE 0 END), 0) AS TotalUnits,
                    COALESCE(SUM(CASE WHEN IsActive = 1 AND Quantity > 0 AND Quantity <= ReorderLevel THEN 1 ELSE 0 END), 0) AS LowStockCount,
                    COALESCE(SUM(CASE WHEN IsActive = 1 AND Quantity = 0 THEN 1 ELSE 0 END), 0) AS OutOfStockCount,
                    COALESCE(SUM(CASE WHEN IsActive = 1 THEN Quantity * CAST(UnitPrice AS REAL) ELSE 0 END), 0) AS TotalValue
                FROM Products;
                """;

            await using var reader = await cmd.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct))
            {
                summary.TotalProducts = reader.GetInt32(0);
                summary.ActiveProducts = reader.GetInt32(1);
                summary.TotalUnitsInStock = reader.GetInt32(2);
                summary.LowStockCount = reader.GetInt32(3);
                summary.OutOfStockCount = reader.GetInt32(4);
                summary.TotalInventoryValue = Math.Round(Convert.ToDecimal(reader.GetDouble(5)), 2);
            }
        }

        await using (var txCmd = connection.CreateCommand())
        {
            txCmd.CommandText = """
                SELECT
                    COUNT(*) AS TxCount,
                    COALESCE(SUM(CASE WHEN QuantityChanged > 0 THEN QuantityChanged ELSE 0 END), 0) AS UnitsIn,
                    COALESCE(SUM(CASE WHEN QuantityChanged < 0 THEN ABS(QuantityChanged) ELSE 0 END), 0) AS UnitsOut
                FROM StockTransactions
                WHERE CreatedAt >= @Since;
                """;
            txCmd.Parameters.AddWithValue("@Since", thirtyDaysAgo);

            await using var reader = await txCmd.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct))
            {
                summary.TransactionsLast30Days = reader.GetInt32(0);
                summary.UnitsInLast30Days = reader.GetInt32(1);
                summary.UnitsOutLast30Days = reader.GetInt32(2);
            }
        }

        return summary;
    }

    public async Task<List<LowStockItemDto>> GetLowStockProductsAsync(int limit = 10, CancellationToken ct = default)
    {
        var items = new List<LowStockItemDto>();
        await using var connection = await OpenConnectionAsync(ct);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT p.Id, p.SKU, p.Name, c.Name AS CategoryName, p.Quantity, p.ReorderLevel, p.UnitPrice
            FROM Products p
            INNER JOIN Categories c ON c.Id = p.CategoryId
            WHERE p.IsActive = 1 AND p.Quantity <= p.ReorderLevel
            ORDER BY (p.Quantity - p.ReorderLevel) ASC, p.Quantity ASC
            LIMIT @Limit;
            """;
        cmd.Parameters.AddWithValue("@Limit", limit);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            items.Add(new LowStockItemDto
            {
                ProductId = reader.GetInt32(0),
                SKU = reader.GetString(1),
                Name = reader.GetString(2),
                CategoryName = reader.GetString(3),
                Quantity = reader.GetInt32(4),
                ReorderLevel = reader.GetInt32(5),
                UnitPrice = Convert.ToDecimal(reader.GetValue(6), CultureInfo.InvariantCulture)
            });
        }

        return items;
    }

    public async Task<List<CategoryValuationDto>> GetCategoryValuationsAsync(CancellationToken ct = default)
    {
        var results = new List<CategoryValuationDto>();
        await using var connection = await OpenConnectionAsync(ct);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                c.Name AS CategoryName,
                COUNT(p.Id) AS ProductCount,
                COALESCE(SUM(CASE WHEN p.IsActive = 1 THEN p.Quantity ELSE 0 END), 0) AS TotalUnits,
                COALESCE(SUM(CASE WHEN p.IsActive = 1 THEN p.Quantity * CAST(p.UnitPrice AS REAL) ELSE 0 END), 0) AS TotalValue
            FROM Categories c
            LEFT JOIN Products p ON p.CategoryId = c.Id
            GROUP BY c.Id, c.Name
            ORDER BY TotalValue DESC, c.Name ASC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            results.Add(new CategoryValuationDto
            {
                CategoryName = reader.GetString(0),
                ProductCount = reader.GetInt32(1),
                TotalUnits = reader.GetInt32(2),
                TotalValue = Math.Round(Convert.ToDecimal(reader.GetDouble(3)), 2)
            });
        }

        return results;
    }

    public async Task<List<MonthlyMovementDto>> GetMonthlyMovementsAsync(int months = 6, CancellationToken ct = default)
    {
        var since = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc)
            .AddMonths(-(months - 1));

        var results = new List<MonthlyMovementDto>();
        await using var connection = await OpenConnectionAsync(ct);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                substr(CreatedAt, 1, 7) AS MonthKey,
                COALESCE(SUM(CASE WHEN QuantityChanged > 0 THEN QuantityChanged ELSE 0 END), 0) AS StockInUnits,
                COALESCE(SUM(CASE WHEN QuantityChanged < 0 THEN ABS(QuantityChanged) ELSE 0 END), 0) AS StockOutUnits,
                COUNT(*) AS TxCount
            FROM StockTransactions
            WHERE CreatedAt >= @Since
            GROUP BY substr(CreatedAt, 1, 7)
            ORDER BY MonthKey ASC;
            """;
        cmd.Parameters.AddWithValue("@Since", FormatUtcForSqlite(since));

        var lookup = new Dictionary<string, MonthlyMovementDto>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var key = reader.GetString(0);
            lookup[key] = new MonthlyMovementDto
            {
                Month = key,
                StockInUnits = reader.GetInt32(1),
                StockOutUnits = reader.GetInt32(2),
                TransactionCount = reader.GetInt32(3)
            };
        }

        for (var i = 0; i < months; i++)
        {
            var m = since.AddMonths(i);
            var key = m.ToString("yyyy-MM");
            if (lookup.TryGetValue(key, out var dto))
            {
                dto.Month = m.ToString("MMM yyyy");
                results.Add(dto);
            }
            else
            {
                results.Add(new MonthlyMovementDto { Month = m.ToString("MMM yyyy") });
            }
        }

        return results;
    }

    public async Task<List<TopMovedProductDto>> GetTopMovedProductsAsync(int limit = 8, CancellationToken ct = default)
    {
        var results = new List<TopMovedProductDto>();
        await using var connection = await OpenConnectionAsync(ct);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                p.Id,
                p.SKU,
                p.Name,
                COALESCE(SUM(ABS(t.QuantityChanged)), 0) AS TotalMoved,
                COUNT(t.Id) AS TxCount
            FROM StockTransactions t
            INNER JOIN Products p ON p.Id = t.ProductId
            GROUP BY p.Id, p.SKU, p.Name
            ORDER BY TotalMoved DESC
            LIMIT @Limit;
            """;
        cmd.Parameters.AddWithValue("@Limit", limit);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            results.Add(new TopMovedProductDto
            {
                ProductId = reader.GetInt32(0),
                SKU = reader.GetString(1),
                Name = reader.GetString(2),
                TotalMovedUnits = reader.GetInt32(3),
                TransactionCount = reader.GetInt32(4)
            });
        }

        return results;
    }

    public async Task<string> ExportTransactionsCsvAsync(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        TransactionType? type = null,
        CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        sb.AppendLine("ReferenceNumber,TimestampUtc,SKU,ProductName,Type,QuantityChanged,QuantityBefore,QuantityAfter,UnitPrice,PerformedBy,Notes");

        await using var connection = await OpenConnectionAsync(ct);
        await using var cmd = connection.CreateCommand();

        var clauses = new List<string>();
        if (fromDate.HasValue)
        {
            clauses.Add("t.CreatedAt >= @FromDate");
            cmd.Parameters.AddWithValue("@FromDate", FormatUtcForSqlite(fromDate.Value.Date));
        }
        if (toDate.HasValue)
        {
            clauses.Add("t.CreatedAt < @ToDate");
            cmd.Parameters.AddWithValue("@ToDate", FormatUtcForSqlite(toDate.Value.Date.AddDays(1)));
        }
        if (type.HasValue)
        {
            clauses.Add("t.Type = @Type");
            cmd.Parameters.AddWithValue("@Type", type.Value.ToString());
        }

        var whereSql = clauses.Count > 0 ? $"WHERE {string.Join(" AND ", clauses)}" : string.Empty;

        cmd.CommandText = $"""
            SELECT
                t.ReferenceNumber,
                t.CreatedAt,
                p.SKU,
                p.Name,
                t.Type,
                t.QuantityChanged,
                t.QuantityBefore,
                t.QuantityAfter,
                t.UnitPriceAtTime,
                u.FullName,
                COALESCE(t.Notes, '')
            FROM StockTransactions t
            INNER JOIN Products p ON p.Id = t.ProductId
            INNER JOIN Users u ON u.Id = t.UserId
            {whereSql}
            ORDER BY t.CreatedAt DESC;
            """;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            sb.Append(EscapeCsv(reader.GetString(0))).Append(',')
              .Append(EscapeCsv(reader.GetString(1))).Append(',')
              .Append(EscapeCsv(reader.GetString(2))).Append(',')
              .Append(EscapeCsv(reader.GetString(3))).Append(',')
              .Append(EscapeCsv(reader.GetString(4))).Append(',')
              .Append(reader.GetInt32(5)).Append(',')
              .Append(reader.GetInt32(6)).Append(',')
              .Append(reader.GetInt32(7)).Append(',')
              .Append(Convert.ToDecimal(reader.GetValue(8), CultureInfo.InvariantCulture).ToString("F2", CultureInfo.InvariantCulture)).Append(',')
              .Append(EscapeCsv(reader.GetString(9))).Append(',')
              .AppendLine(EscapeCsv(reader.GetString(10)));
        }

        return sb.ToString();
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        // Neutralize spreadsheet formula injection
        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            value = "'" + value;
        }

        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }
}
