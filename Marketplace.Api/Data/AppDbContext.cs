using Microsoft.EntityFrameworkCore;
using Marketplace.Core;

namespace Marketplace.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<PickupPoint> PickupPoints => Set<PickupPoint>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // исходные
        modelBuilder.Entity<Category>().HasData(
            new Category { Id = 1, Name = "Электроника" },
            new Category { Id = 2, Name = "Одежда" },
            new Category { Id = 3, Name = "Книги" }
        );

        modelBuilder.Entity<PickupPoint>().HasData(
            new PickupPoint { Id = 1, Name = "ПВЗ №1 Центр", Address = "ул. Ленина, д. 15" },
            new PickupPoint { Id = 2, Name = "ПВЗ №2 Север", Address = "пр. Мира, д. 42" }
        );
    }
}