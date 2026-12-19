namespace Marketplace.Core;

public record RegisterDto(
    string Login,
    string Password,
    string ConfirmPassword);

public record LoginDto(
    string Login,
    string Password);

public record AuthResponseDto(
    string Token,
    string Role,
    string Login,
    int UserId);

public record ProductWriteDto(
    string Name,
    string Description,
    decimal Price,
    int StockQuantity,
    string UnitsPerPackage,
    string ImagePath,
    bool IsAvailable,
    int CategoryId);

public record AddToCartDto(
    int ProductId,
    int Quantity);

public record UpdateCartItemDto(
    int Quantity);

public record CreateOrderDto(
    string DeliveryType,
    string? DeliveryAddress,
    int? PickupPointId,
    int? SingleProductId,
    int SingleProductQuantity = 1);

public record CreateReviewDto(
    int ProductId,
    int Rating,
    string Comment);

public record UpdateOrderStatusDto(
    string Status);

public record CategoryWriteDto(
    string Name);

public record PickupPointWriteDto(
    string Name,
    string Address,
    bool IsActive);