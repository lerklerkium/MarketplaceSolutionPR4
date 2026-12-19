using Marketplace.Api.Services;
using Marketplace.Core;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Api.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (!await db.Users.AnyAsync(x => x.Login == "admin"))
        {
            db.Users.Add(new User
            {
                Login = "admin",
                PasswordHash = PasswordHasher.HashPassword("admin123"),
                Role = "Admin"
            });
        }

        if (!await db.Categories.AnyAsync())
        {
            db.Categories.AddRange(
                new Category { Name = "Электроника" },
                new Category { Name = "Одежда" },
                new Category { Name = "Книги" });
        }

        if (!await db.PickupPoints.AnyAsync())
        {
            db.PickupPoints.AddRange(
                new PickupPoint
                {
                    Name = "ПВЗ №1 Центр",
                    Address = "ул. Ленина, д. 15",
                    IsActive = true
                },
                new PickupPoint
                {
                    Name = "ПВЗ №2 Север",
                    Address = "пр. Мира, д. 42",
                    IsActive = true
                });
        }

        await db.SaveChangesAsync();

        if (!await db.Products.AnyAsync())
        {
            var electronics = await db.Categories
                .FirstAsync(x => x.Name == "Электроника");
            var clothes = await db.Categories
                .FirstAsync(x => x.Name == "Одежда");
            var books = await db.Categories
                .FirstAsync(x => x.Name == "Книги");

            db.Products.AddRange(
                new Product
                {
                    Name = "Беспроводные наушники",
                    Description = "Беспроводные наушники с шумоподавлением.",
                    Price = 2500,
                    StockQuantity = 10,
                    UnitsPerPackage = "1 шт.",
                    ImagePath = "headphones.jpg",
                    CategoryId = electronics.Id,
                    IsAvailable = true
                },
                new Product
                {
                    Name = "Футболка C# Developer",
                    Description = "Хлопковая футболка размера M.",
                    Price = 550,
                    StockQuantity = 20,
                    UnitsPerPackage = "1 шт.",
                    ImagePath = "tshirt.jpg",
                    CategoryId = clothes.Id,
                    IsAvailable = true
                },
                new Product
                {
                    Name = "Книга «Рефакторинг»",
                    Description = "Мартин Фаулер. Рефакторинг кода.",
                    Price = 1200,
                    StockQuantity = 5,
                    UnitsPerPackage = "1 шт.",
                    ImagePath = "refactoring.jpg",
                    CategoryId = books.Id,
                    IsAvailable = true
                });
        }

        await db.SaveChangesAsync();
    }
}