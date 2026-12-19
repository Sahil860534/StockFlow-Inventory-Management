namespace InventoryManagement.Web.Models;

public enum UserRole
{
    Admin = 1,
    Manager = 2,
    Staff = 3
}

public enum TransactionType
{
    StockIn = 1,
    StockOut = 2,
    Adjustment = 3
}
