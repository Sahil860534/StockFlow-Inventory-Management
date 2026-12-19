using InventoryManagement.Web.Data;
using InventoryManagement.Web.Models;
using InventoryManagement.Web.Models.Entities;
using InventoryManagement.Web.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Web.Controllers;

[Authorize(Policy = "RequireAdmin")]
public class AdminController : Controller
{
    private readonly AppDbContext _db;
    private readonly IPasswordHasher<User> _hasher;

    public AdminController(AppDbContext db, IPasswordHasher<User> hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    [HttpGet]
    public async Task<IActionResult> Users(CancellationToken ct)
    {
        var users = await _db.Users
            .AsNoTracking()
            .OrderBy(u => u.Role)
            .ThenBy(u => u.FullName)
            .ToListAsync(ct);

        return View(users);
    }

    [HttpPost]
    public async Task<IActionResult> CreateUser(CreateUserViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Please provide a valid name, email, role, and password (8+ chars).";
            return RedirectToAction(nameof(Users));
        }

        var normalized = model.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == normalized, ct))
        {
            TempData["Error"] = $"A user with email '{model.Email}' already exists.";
            return RedirectToAction(nameof(Users));
        }

        var user = new User
        {
            FullName = model.FullName.Trim(),
            Email = normalized,
            Role = model.Role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _hasher.HashPassword(user, model.Password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);
        TempData["Success"] = $"User '{user.FullName}' created with role {user.Role}.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    public async Task<IActionResult> UpdateRole(int id, UserRole role, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null)
            return NotFound();

        user.Role = role;
        await _db.SaveChangesAsync(ct);
        TempData["Success"] = $"Updated role for '{user.FullName}' to {role}.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleUserActive(int id, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null)
            return NotFound();

        if (user.Email.Equals(User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value, StringComparison.OrdinalIgnoreCase))
        {
            TempData["Error"] = "You cannot deactivate your own admin account.";
            return RedirectToAction(nameof(Users));
        }

        user.IsActive = !user.IsActive;
        await _db.SaveChangesAsync(ct);
        TempData["Success"] = $"Account '{user.Email}' is now {(user.IsActive ? "Active" : "Disabled")}.";
        return RedirectToAction(nameof(Users));
    }

    [HttpGet]
    public async Task<IActionResult> AuditLogs(string? method = null, CancellationToken ct = default)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(method))
            query = query.Where(l => l.HttpMethod == method.ToUpperInvariant());

        var logs = await query
            .OrderByDescending(l => l.CreatedAt)
            .Take(100)
            .ToListAsync(ct);

        return View(new AuditLogListViewModel { MethodFilter = method, Logs = logs });
    }

    [HttpGet]
    public async Task<IActionResult> SystemStatus(CancellationToken ct)
    {
        var applied = (await _db.Database.GetAppliedMigrationsAsync(ct)).ToList();
        var pending = (await _db.Database.GetPendingMigrationsAsync(ct)).ToList();

        var model = new SystemStatusViewModel
        {
            DatabaseProvider = _db.Database.ProviderName ?? "Unknown",
            AppliedMigrations = applied,
            PendingMigrations = pending,
            UsersCount = await _db.Users.CountAsync(ct),
            ProductsCount = await _db.Products.CountAsync(ct),
            CategoriesCount = await _db.Categories.CountAsync(ct),
            SuppliersCount = await _db.Suppliers.CountAsync(ct),
            TransactionsCount = await _db.StockTransactions.CountAsync(ct),
            AuditLogsCount = await _db.AuditLogs.CountAsync(ct),
            MiddlewarePipeline = new List<string>
            {
                "1. GlobalExceptionMiddleware — RFC 7807 ProblemDetails (API) / safe error redirect (MVC)",
                "2. CorrelationAndTimingMiddleware — X-Correlation-ID tracing & X-Response-Time-Ms Stopwatch",
                "3. SecurityHeadersMiddleware — CSP, X-Frame-Options: DENY, X-Content-Type-Options: nosniff",
                "4. StaticFiles — Serves wwwroot assets directly",
                "5. Routing — Endpoint resolution",
                "6. RateLimiter — Global 180/min + Auth 15/min fixed-window protection",
                "7. Authentication — HttpOnly SameSite Cookie authentication",
                "8. Authorization — Role-based policies (Admin / Manager / Staff)",
                "9. AuditLoggingMiddleware — Persists POST/PUT/PATCH/DELETE events to SQLite AuditLogs"
            }
        };

        return View(model);
    }
}
