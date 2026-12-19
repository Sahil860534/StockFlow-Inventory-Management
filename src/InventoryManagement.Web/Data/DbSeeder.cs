using InventoryManagement.Web.Models;
using InventoryManagement.Web.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Web.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, IPasswordHasher<User> passwordHasher)
    {
        // Users (idempotent check)
        if (!await db.Users.AnyAsync())
        {
            var admin = new User
            {
                FullName = "Sahil Rane",
                Email = "admin@stockflow.local",
                Role = UserRole.Admin,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddDays(-60)
            };
            admin.PasswordHash = passwordHasher.HashPassword(admin, "Admin@123");

            var manager = new User
            {
                FullName = "Priya Nair",
                Email = "manager@stockflow.local",
                Role = UserRole.Manager,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddDays(-45)
            };
            manager.PasswordHash = passwordHasher.HashPassword(manager, "Manager@123");

            var staff = new User
            {
                FullName = "Rohan Kulkarni",
                Email = "staff@stockflow.local",
                Role = UserRole.Staff,
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddDays(-30)
            };
            staff.PasswordHash = passwordHasher.HashPassword(staff, "Staff@123");

            db.Users.AddRange(admin, manager, staff);
            await db.SaveChangesAsync();
        }
        else
        {
            // Keep existing seeded admin account name synchronized across restarts
            var existingAdmin = await db.Users.FirstOrDefaultAsync(u => u.Email == "admin@stockflow.local");
            if (existingAdmin is not null && existingAdmin.FullName == "Aarav Mehta")
            {
                existingAdmin.FullName = "Sahil Rane";
                await db.SaveChangesAsync();
            }
        }

        // Categories
        if (!await db.Categories.AnyAsync())
        {
            db.Categories.AddRange(
                new Category { Name = "Electronics", Description = "Computing hardware, peripherals, and displays" },
                new Category { Name = "Networking", Description = "Routers, managed switches, cables, and access points" },
                new Category { Name = "Office Supplies", Description = "Ergonomic seating, stationery, and desk gear" },
                new Category { Name = "Storage & Media", Description = "SSDs, HDDs, enclosures, and backup drives" },
                new Category { Name = "Power & Accessories", Description = "UPS systems, surge protectors, docks, and adapters" }
            );
            await db.SaveChangesAsync();
        }

        // Suppliers
        if (!await db.Suppliers.AnyAsync())
        {
            db.Suppliers.AddRange(
                new Supplier
                {
                    Name = "NexCore Components",
                    ContactEmail = "orders@nexcore.example",
                    Phone = "+1 (555) 234-8890",
                    Address = "410 Innovation Pkwy, Austin, TX"
                },
                new Supplier
                {
                    Name = "VoltEdge Distribution",
                    ContactEmail = "supply@voltedge.example",
                    Phone = "+1 (555) 890-1123",
                    Address = "78 Harbor Blvd, Seattle, WA"
                },
                new Supplier
                {
                    Name = "OrbitOffice Wholesale",
                    ContactEmail = "sales@orbitoffice.example",
                    Phone = "+1 (555) 412-5560",
                    Address = "1220 Market St, Chicago, IL"
                }
            );
            await db.SaveChangesAsync();
        }

        // Products
        if (!await db.Products.AnyAsync())
        {
            var cats = await db.Categories.ToDictionaryAsync(c => c.Name, c => c.Id);
            var sups = await db.Suppliers.ToDictionaryAsync(s => s.Name, s => s.Id);

            db.Products.AddRange(
                new Product { SKU = "ELC-1001", Name = "27\" 4K IPS Monitor", Description = "UltraSharp color-calibrated USB-C display", CategoryId = cats["Electronics"], SupplierId = sups["NexCore Components"], Quantity = 24, ReorderLevel = 8, UnitPrice = 389.00m, Location = "A1-R2" },
                new Product { SKU = "ELC-1002", Name = "Mechanical Keyboard Pro", Description = "Hot-swappable tactile switch wireless keyboard", CategoryId = cats["Electronics"], SupplierId = sups["NexCore Components"], Quantity = 42, ReorderLevel = 15, UnitPrice = 119.50m, Location = "A1-R4" },
                new Product { SKU = "ELC-1003", Name = "Precision Wireless Mouse", Description = "Ergonomic 8000 DPI multi-device mouse", CategoryId = cats["Electronics"], SupplierId = sups["NexCore Components"], Quantity = 6, ReorderLevel = 12, UnitPrice = 79.00m, Location = "A1-R5" },
                new Product { SKU = "NET-2001", Name = "24-Port Gigabit Switch", Description = "Managed L2+ PoE+ rackmount network switch", CategoryId = cats["Networking"], SupplierId = sups["VoltEdge Distribution"], Quantity = 9, ReorderLevel = 5, UnitPrice = 299.00m, Location = "B2-R1" },
                new Product { SKU = "NET-2002", Name = "Wi-Fi 6E Access Point", Description = "Ceiling-mount tri-band enterprise AP", CategoryId = cats["Networking"], SupplierId = sups["VoltEdge Distribution"], Quantity = 3, ReorderLevel = 10, UnitPrice = 179.00m, Location = "B2-R3" },
                new Product { SKU = "NET-2003", Name = "Cat6A Patch Cable (5m)", Description = "Shielded 10GbE snagless Ethernet cable", CategoryId = cats["Networking"], SupplierId = sups["VoltEdge Distribution"], Quantity = 140, ReorderLevel = 40, UnitPrice = 11.25m, Location = "B3-BIN1" },
                new Product { SKU = "STR-3001", Name = "2TB NVMe Gen4 SSD", Description = "7300 MB/s read speed M.2 solid-state drive", CategoryId = cats["Storage & Media"], SupplierId = sups["NexCore Components"], Quantity = 31, ReorderLevel = 10, UnitPrice = 149.99m, Location = "C1-R1" },
                new Product { SKU = "STR-3002", Name = "8TB NAS Hard Drive", Description = "7200 RPM CMR enterprise storage drive", CategoryId = cats["Storage & Media"], SupplierId = sups["NexCore Components"], Quantity = 5, ReorderLevel = 8, UnitPrice = 219.00m, Location = "C1-R2" },
                new Product { SKU = "OFF-4001", Name = "Ergonomic Mesh Chair", Description = "Adjustable lumbar support swivel chair", CategoryId = cats["Office Supplies"], SupplierId = sups["OrbitOffice Wholesale"], Quantity = 14, ReorderLevel = 6, UnitPrice = 275.00m, Location = "D1-FLOOR" },
                new Product { SKU = "OFF-4002", Name = "Dual Monitor Arm", Description = "Gas-spring VESA desk mount up to 32\"", CategoryId = cats["Office Supplies"], SupplierId = sups["OrbitOffice Wholesale"], Quantity = 18, ReorderLevel = 8, UnitPrice = 89.00m, Location = "D2-R1" },
                new Product { SKU = "PWR-5001", Name = "1500VA Smart UPS", Description = "Pure sine wave battery backup unit", CategoryId = cats["Power & Accessories"], SupplierId = sups["VoltEdge Distribution"], Quantity = 4, ReorderLevel = 6, UnitPrice = 249.00m, Location = "E1-FLOOR" },
                new Product { SKU = "PWR-5002", Name = "Thunderbolt 4 Dock", Description = "11-in-1 96W PD workstation docking station", CategoryId = cats["Power & Accessories"], SupplierId = sups["VoltEdge Distribution"], Quantity = 19, ReorderLevel = 7, UnitPrice = 199.00m, Location = "E2-R2" }
            );
            await db.SaveChangesAsync();
        }

        // Seed realistic historical StockTransactions spanning the last 5 months
        if (!await db.StockTransactions.AnyAsync())
        {
            var products = await db.Products.ToListAsync();
            var users = await db.Users.ToListAsync();
            var admin = users.First(u => u.Role == UserRole.Admin);
            var manager = users.First(u => u.Role == UserRole.Manager);
            var staff = users.First(u => u.Role == UserRole.Staff);

            var now = DateTime.UtcNow;
            var seedData = new List<(string sku, User user, TransactionType type, int delta, int daysAgo, string note)>
            {
                ("ELC-1001", admin, TransactionType.StockIn, 20, 128, "Initial quarterly purchase order"),
                ("ELC-1002", manager, TransactionType.StockIn, 35, 120, "Bulk restock from NexCore"),
                ("NET-2003", staff, TransactionType.StockIn, 120, 112, "Warehouse replenishment batch"),
                ("ELC-1001", staff, TransactionType.StockOut, -6, 98, "Engineering onboarding allocation"),
                ("STR-3001", manager, TransactionType.StockIn, 25, 92, "Server upgrade reserve"),
                ("OFF-4001", manager, TransactionType.StockIn, 12, 85, "New floor seating delivery"),
                ("NET-2001", staff, TransactionType.StockOut, -4, 70, "Branch office rack rollout"),
                ("ELC-1003", staff, TransactionType.StockOut, -10, 62, "IT helpdesk dispatch"),
                ("PWR-5001", manager, TransactionType.StockIn, 8, 56, "Data closet backup order"),
                ("STR-3002", staff, TransactionType.StockOut, -5, 45, "NAS array replacement"),
                ("NET-2002", staff, TransactionType.StockOut, -7, 38, "Floor 3 wireless refresh"),
                ("PWR-5002", manager, TransactionType.StockIn, 15, 31, "Hybrid workstation kit order"),
                ("ELC-1002", staff, TransactionType.StockOut, -8, 22, "Sales team hardware refresh"),
                ("OFF-4002", manager, TransactionType.Adjustment, -2, 14, "Cycle count correction (damaged clamps)"),
                ("STR-3001", staff, TransactionType.StockOut, -6, 9, "Workstation imaging rollout"),
                ("ELC-1001", manager, TransactionType.StockIn, 10, 4, "Express restock arrival"),
                ("PWR-5001", staff, TransactionType.StockOut, -2, 2, "Emergency lab UPS replacement")
            };

            var txIndex = 1;
            foreach (var item in seedData)
            {
                var p = products.FirstOrDefault(x => x.SKU == item.sku);
                if (p is null) continue;

                var after = p.Quantity;
                var before = Math.Max(0, after - item.delta);
                var created = now.AddDays(-item.daysAgo);

                db.StockTransactions.Add(new StockTransaction
                {
                    ReferenceNumber = $"TXN-{created:yyyyMM}-{txIndex:D4}",
                    ProductId = p.Id,
                    UserId = item.user.Id,
                    Type = item.type,
                    QuantityChanged = item.delta,
                    QuantityBefore = before,
                    QuantityAfter = after,
                    UnitPriceAtTime = p.UnitPrice,
                    Notes = item.note,
                    CreatedAt = created
                });
                txIndex++;
            }

            await db.SaveChangesAsync();
        }
    }
}
