using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Marketplace.Core;

public class User
{
    public int Id { get; set; }
    public string Login { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
}

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public string UnitsPerPackage { get; set; } = "1 шт.";
    public string ImagePath { get; set; } = "placeholder.png";
    public bool IsAvailable { get; set; } = true;

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    // Рейтинг вычисляется по отзывам и не дублируется в БД.
    [NotMapped]
    public double AverageRating { get; set; }

    [NotMapped]
    public string AvailabilityText =>
        !IsAvailable
            ? "Снят с продажи"
            : StockQuantity > 0
                ? $"В наличии: {StockQuantity}"
                : "Нет в наличии";
}

public class PickupPoint
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class CartItem
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int Quantity { get; set; }

    [NotMapped]
    public decimal LineTotal => (Product?.Price ?? 0) * Quantity;
}

public class Favorite
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
}

public class Order
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public decimal TotalSum { get; set; }

    // "Курьер" или "Самовывоз".
    public string DeliveryType { get; set; } = "Самовывоз";

    // Для ПВЗ здесь также сохраняется снимок названия и адреса.
    public string? DeliveryAddress { get; set; }

    public int? PickupPointId { get; set; }
    public PickupPoint? PickupPoint { get; set; }

    public string Status { get; set; } = OrderStatuses.Created;
    public List<OrderItem> Items { get; set; } = new();
}

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public Product? Product { get; set; }
    public int Quantity { get; set; }

    // Историческая цена, не зависящая от последующего изменения Product.Price.
    public decimal PriceAtPurchase { get; set; }

    [NotMapped]
    public decimal LineTotal => PriceAtPurchase * Quantity;
}

public class Review
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int UserId { get; set; }

    [JsonIgnore]
    public User? User { get; set; }

    // Заполняется только при возврате отзыва из API.
    [NotMapped]
    public string UserLogin { get; set; } = string.Empty;

    public int Rating { get; set; }
    public string Comment { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public static class OrderStatuses
{
    public const string Created = "Оформлен";
    public const string Processing = "В обработке";
    public const string InDelivery = "Передан в доставку";
    public const string Ready = "Готов к выдаче";
    public const string Received = "Получен";
    public const string Cancelled = "Отменён";

    public static readonly string[] All =
    {
        Created,
        Processing,
        InDelivery,
        Ready,
        Received,
        Cancelled
    };
}