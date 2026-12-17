namespace Marketplace.Core;

public record RegisterDto(string Login, string Password, string FullName);
public record LoginDto(string Login, string Password);
public record AuthResponseDto(string Token, string Role, string Login, int UserId);

public record CreateProductDto(string Name, string Description, decimal Price, int StockQuantity, string UnitsPerPackage, int CategoryId);
public record UpdateProductDto(string Name, string Description, decimal Price, int StockQuantity, bool IsAvailable, int CategoryId);

public record AddToCartDto(int ProductId, int Quantity);
public record CreateOrderDto(string DeliveryType, string? DeliveryAddress, int? PickupPointId, int? SingleProductId);

public record CreateReviewDto(int ProductId, int Rating, string Comment);