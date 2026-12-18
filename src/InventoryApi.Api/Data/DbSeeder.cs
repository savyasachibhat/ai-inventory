using InventoryApi.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Api.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Categories.AnyAsync())
        {
            return;
        }

        var electronics = new Category { Name = "Electronics" };
        var groceries = new Category { Name = "Groceries" };
        var stationery = new Category { Name = "Stationery" };
        db.Categories.AddRange(electronics, groceries, stationery);
        await db.SaveChangesAsync();

        db.Products.AddRange(
            new Product { Sku = "ELEC-001", Name = "Wireless Mouse", Description = "2.4GHz wireless mouse", Price = 599.00m, StockQuantity = 150, CategoryId = electronics.Id },
            new Product { Sku = "ELEC-002", Name = "USB-C Charger", Description = "20W fast charger", Price = 899.00m, StockQuantity = 0, CategoryId = electronics.Id },
            new Product { Sku = "GRO-100", Name = "Basmati Rice 5kg", Description = "Premium long-grain rice", Price = 450.00m, StockQuantity = 80, CategoryId = groceries.Id },
            new Product { Sku = "GRO-101", Name = "Parle-G Biscuits", Description = "Pack of 10", Price = 20.00m, StockQuantity = 500, CategoryId = groceries.Id },
            new Product { Sku = "STA-050", Name = "Gel Pen Pack of 10", Description = "Blue ink, 0.5mm tip", Price = 90.00m, StockQuantity = 300, CategoryId = stationery.Id });

        await db.SaveChangesAsync();
    }
}
