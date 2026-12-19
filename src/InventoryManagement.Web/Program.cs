using System.Threading.RateLimiting;
using InventoryManagement.Web.Data;
using InventoryManagement.Web.Middleware;
using InventoryManagement.Web.Models.Entities;
using InventoryManagement.Web.Repositories.Implementations;
using InventoryManagement.Web.Repositories.Interfaces;
using InventoryManagement.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Ensure SQLite folder exists and resolve relative Data Source against ContentRootPath
// so `dotnet run --project src/InventoryManagement.Web` works from any directory.
var rawConnStr = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=App_Data/stockflow_inventory.db";
var sqliteBuilder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(rawConnStr);
if (!string.IsNullOrWhiteSpace(sqliteBuilder.DataSource)
    && sqliteBuilder.DataSource != ":memory:"
    && !Path.IsPathRooted(sqliteBuilder.DataSource))
{
    sqliteBuilder.DataSource = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, sqliteBuilder.DataSource));
}
var dbDir = Path.GetDirectoryName(sqliteBuilder.DataSource);
if (!string.IsNullOrWhiteSpace(dbDir))
{
    Directory.CreateDirectory(dbDir);
}
var connStr = sqliteBuilder.ToString();
builder.Configuration["ConnectionStrings:DefaultConnection"] = connStr;

// Database: Entity Framework Core (SQLite)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connStr));

// Data Access Repositories & Services
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IAdoInventoryRepository, AdoInventoryRepository>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<InventoryService>();

// Secure Cookie Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.LogoutPath = "/Account/Logout";
        options.Cookie.Name = "StockFlow.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;

        // Return 401/403 for API calls instead of redirecting to login HTML
        options.Events.OnRedirectToLogin = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
    });

// Role-based Authorization Policies
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("RequireAdmin", p => p.RequireRole("Admin"))
    .AddPolicy("RequireManagerOrAdmin", p => p.RequireRole("Admin", "Manager"))
    .AddPolicy("RequireStaffOrAbove", p => p.RequireRole("Admin", "Manager", "Staff"));

// Rate limiting middleware (protects login and API endpoints)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.PermitLimit = 15;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "local",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 180,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(1)
            }));
});

// Antiforgery for MVC forms
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// MVC + API Controllers
builder.Services.AddControllersWithViews(options =>
{
    // Automatically validate anti-forgery tokens on MVC POST/PUT/DELETE (API controllers use [ApiController])
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

// OpenAPI / Swagger for REST API documentation
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "StockFlow Inventory Management API",
        Version = "v1",
        Description = "ASP.NET Core 8 REST API backed by Entity Framework Core and ADO.NET."
    });
});

// Remove Kestrel Server header
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.AddServerHeader = false;
});

var app = builder.Build();

// Apply EF Core Migrations & Seed initial data automatically
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db, hasher);
}

// ============================================================
// SECURE MIDDLEWARE PIPELINE (order matters!)
// ============================================================
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<CorrelationAndTimingMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "StockFlow API v1"));
}
else
{
    app.UseHsts();
}

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<AuditLoggingMiddleware>();

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// Expose Program class for WebApplicationFactory integration tests
public partial class Program { }
