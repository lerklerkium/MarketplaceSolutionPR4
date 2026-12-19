using Marketplace.Api.Data;
using Marketplace.Api.Services;
using Marketplace.Core;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
{
    options.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddSingleton<JwtService>();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Marketplace API",
        Version = "v1"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    c.AddSecurityRequirement(_ => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer"),
            new List<string>()
        }
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    try
    {
        Console.WriteLine("Database initialization started.");

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.EnsureCreatedAsync();
        await DbSeeder.SeedAsync(db);

        Console.WriteLine("Database initialization completed.");
    }
    catch (Exception ex)
    {
        Console.WriteLine("========== DATABASE STARTUP ERROR ==========");
        Console.WriteLine(ex.ToString());
        Console.WriteLine("============================================");
        throw;
    }
}

app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => Results.Redirect("/swagger"));

// Авторизация и регистрация.

app.MapPost("/api/auth/register", async (
    AppDbContext db,
    RegisterDto dto) =>
{
    var login = dto.Login?.Trim() ?? string.Empty;

    if (login.Length < 3)
        return Results.BadRequest("Логин должен содержать не менее 3 символов.");

    if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 6)
        return Results.BadRequest("Пароль должен содержать не менее 6 символов.");

    if (dto.Password != dto.ConfirmPassword)
        return Results.BadRequest("Пароли не совпадают.");

    if (await db.Users.AnyAsync(x => x.Login == login))
        return Results.BadRequest("Пользователь с таким логином уже существует.");

    db.Users.Add(new User
    {
        Login = login,
        PasswordHash = PasswordHasher.HashPassword(dto.Password),
        Role = "User"
    });

    await db.SaveChangesAsync();
    return Results.Ok("Регистрация выполнена успешно.");
});

app.MapPost("/api/auth/login", async (
    AppDbContext db,
    JwtService jwt,
    LoginDto dto) =>
{
    var login = dto.Login?.Trim() ?? string.Empty;
    var user = await db.Users.FirstOrDefaultAsync(x => x.Login == login);

    if (user == null ||
        !PasswordHasher.VerifyPassword(dto.Password, user.PasswordHash))
    {
        return Results.Unauthorized();
    }

    return Results.Ok(new AuthResponseDto(
        jwt.GenerateToken(user),
        user.Role,
        user.Login,
        user.Id));
});

// Каталог доступен гостям.

app.MapGet("/api/products", async (
    AppDbContext db,
    string? search,
    int? categoryId,
    decimal? minPrice,
    decimal? maxPrice) =>
{
    var query = db.Products
        .Include(x => x.Category)
        .AsNoTracking()
        .AsQueryable();

    if (!string.IsNullOrWhiteSpace(search))
    {
        var value = search.Trim().ToLower();
        query = query.Where(x => x.Name.ToLower().Contains(value));
    }

    if (categoryId.HasValue && categoryId.Value > 0)
        query = query.Where(x => x.CategoryId == categoryId.Value);

    if (minPrice.HasValue)
        query = query.Where(x => x.Price >= minPrice.Value);

    if (maxPrice.HasValue)
        query = query.Where(x => x.Price <= maxPrice.Value);

    var products = await query.OrderBy(x => x.Name).ToListAsync();
    return Results.Ok(await WithRatingsAsync(db, products));
});

app.MapGet("/api/products/{id:int}", async (AppDbContext db, int id) =>
{
    var product = await db.Products
        .Include(x => x.Category)
        .AsNoTracking()
        .FirstOrDefaultAsync(x => x.Id == id);

    if (product == null)
        return Results.NotFound();

    var products = await WithRatingsAsync(db, new List<Product> { product });
    return Results.Ok(products[0]);
});

app.MapGet("/api/categories", async (AppDbContext db) =>
    Results.Ok(await db.Categories.OrderBy(x => x.Name).ToListAsync()));

app.MapGet("/api/pickuppoints", async (AppDbContext db) =>
    Results.Ok(await db.PickupPoints.OrderBy(x => x.Name).ToListAsync()));

// Корзина.

app.MapGet("/api/cart", async (AppDbContext db, HttpContext ctx) =>
{
    var userId = GetUserId(ctx.User);
    var items = await db.CartItems
        .Include(x => x.Product)
        .Where(x => x.UserId == userId)
        .AsNoTracking()
        .ToListAsync();

    return Results.Ok(items);
}).RequireAuthorization();

app.MapPost("/api/cart", async (
    AppDbContext db,
    HttpContext ctx,
    AddToCartDto dto) =>
{
    if (dto.Quantity <= 0)
        return Results.BadRequest("Количество должно быть больше нуля.");

    var userId = GetUserId(ctx.User);
    var product = await db.Products.FindAsync(dto.ProductId);

    if (product == null)
        return Results.NotFound("Товар не найден.");

    if (!product.IsAvailable || product.StockQuantity <= 0)
        return Results.BadRequest("Товар недоступен для покупки.");

    var item = await db.CartItems.FirstOrDefaultAsync(x =>
        x.UserId == userId && x.ProductId == dto.ProductId);

    var newQuantity = dto.Quantity + (item?.Quantity ?? 0);

    if (newQuantity > product.StockQuantity)
        return Results.BadRequest("В корзине не может быть больше товара, чем на складе.");

    if (item == null)
    {
        db.CartItems.Add(new CartItem
        {
            UserId = userId,
            ProductId = dto.ProductId,
            Quantity = dto.Quantity
        });
    }
    else
    {
        item.Quantity = newQuantity;
    }

    await db.SaveChangesAsync();
    return Results.Ok();
}).RequireAuthorization();

app.MapPatch("/api/cart/{id:int}", async (
    AppDbContext db,
    HttpContext ctx,
    int id,
    UpdateCartItemDto dto) =>
{
    if (dto.Quantity <= 0)
        return Results.BadRequest("Количество должно быть больше нуля.");

    var userId = GetUserId(ctx.User);
    var item = await db.CartItems
        .Include(x => x.Product)
        .FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId);

    if (item == null)
        return Results.NotFound();

    if (item.Product == null || !item.Product.IsAvailable)
        return Results.BadRequest("Товар недоступен.");

    if (dto.Quantity > item.Product.StockQuantity)
        return Results.BadRequest("Недостаточно товара на складе.");

    item.Quantity = dto.Quantity;
    await db.SaveChangesAsync();
    return Results.Ok();
}).RequireAuthorization();

app.MapDelete("/api/cart/{id:int}", async (
    AppDbContext db,
    HttpContext ctx,
    int id) =>
{
    var userId = GetUserId(ctx.User);
    var item = await db.CartItems
        .FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId);

    if (item == null)
        return Results.NotFound();

    db.CartItems.Remove(item);
    await db.SaveChangesAsync();
    return Results.Ok();
}).RequireAuthorization();

// Избранное.

app.MapGet("/api/favorites", async (AppDbContext db, HttpContext ctx) =>
{
    var userId = GetUserId(ctx.User);
    var items = await db.Favorites
        .Include(x => x.Product)
        .Where(x => x.UserId == userId)
        .AsNoTracking()
        .ToListAsync();

    return Results.Ok(items);
}).RequireAuthorization();

app.MapPost("/api/favorites/{productId:int}", async (
    AppDbContext db,
    HttpContext ctx,
    int productId) =>
{
    if (!await db.Products.AnyAsync(x => x.Id == productId))
        return Results.NotFound("Товар не найден.");

    var userId = GetUserId(ctx.User);

    if (!await db.Favorites.AnyAsync(x =>
        x.UserId == userId && x.ProductId == productId))
    {
        db.Favorites.Add(new Favorite
        {
            UserId = userId,
            ProductId = productId
        });

        await db.SaveChangesAsync();
    }

    return Results.Ok();
}).RequireAuthorization();

app.MapDelete("/api/favorites/{productId:int}", async (
    AppDbContext db,
    HttpContext ctx,
    int productId) =>
{
    var userId = GetUserId(ctx.User);
    var item = await db.Favorites.FirstOrDefaultAsync(x =>
        x.UserId == userId && x.ProductId == productId);

    if (item != null)
    {
        db.Favorites.Remove(item);
        await db.SaveChangesAsync();
    }

    return Results.Ok();
}).RequireAuthorization();

// Оформление заказа.

app.MapPost("/api/orders", async (
    AppDbContext db,
    HttpContext ctx,
    CreateOrderDto dto) =>
{
    var userId = GetUserId(ctx.User);
    await using var transaction = await db.Database.BeginTransactionAsync();

    List<(Product Product, int Quantity)> lines;
    List<CartItem> cartItems = new();

    if (dto.SingleProductId.HasValue)
    {
        if (dto.SingleProductQuantity <= 0)
            return Results.BadRequest("Некорректное количество товара.");

        var product = await db.Products
            .FindAsync(dto.SingleProductId.Value);

        if (product == null)
            return Results.NotFound("Товар не найден.");

        lines = new List<(Product, int)>
        {
            (product, dto.SingleProductQuantity)
        };
    }
    else
    {
        cartItems = await db.CartItems
            .Include(x => x.Product)
            .Where(x => x.UserId == userId)
            .ToListAsync();

        if (cartItems.Count == 0)
            return Results.BadRequest("Корзина пуста.");

        if (cartItems.Any(x => x.Product == null))
            return Results.BadRequest("Корзина содержит несуществующий товар.");

        lines = cartItems
            .Select(x => (x.Product!, x.Quantity))
            .ToList();
    }

    foreach (var (product, quantity) in lines)
    {
        if (quantity <= 0)
            return Results.BadRequest("Некорректное количество товара.");

        if (!product.IsAvailable)
            return Results.BadRequest($"Товар «{product.Name}» снят с продажи.");

        if (product.StockQuantity < quantity)
        {
            return Results.BadRequest(
                $"Недостаточно товара «{product.Name}» на складе. " +
                $"Доступно: {product.StockQuantity}.");
        }
    }

    var total = lines.Sum(x => x.Product.Price * x.Quantity);
    string deliveryType;
    string deliveryAddress;
    int? pickupPointId = null;

    if (dto.DeliveryType == "Courier")
    {
        if (total <= 600)
        {
            return Results.BadRequest(
                "Курьерская доставка доступна только при сумме более 600 рублей.");
        }

        if (string.IsNullOrWhiteSpace(dto.DeliveryAddress))
            return Results.BadRequest("Укажите адрес доставки.");

        deliveryType = "Курьер";
        deliveryAddress = dto.DeliveryAddress.Trim();
    }
    else if (dto.DeliveryType == "PickupPoint")
    {
        if (!dto.PickupPointId.HasValue)
            return Results.BadRequest("Выберите пункт выдачи.");

        var point = await db.PickupPoints.FindAsync(dto.PickupPointId.Value);

        if (point == null || !point.IsActive)
            return Results.BadRequest("Выбранный ПВЗ недоступен.");

        deliveryType = "Самовывоз";
        deliveryAddress = $"{point.Name}, {point.Address}";
        pickupPointId = point.Id;
    }
    else
    {
        return Results.BadRequest("Неизвестный способ получения.");
    }

    var order = new Order
    {
        UserId = userId,
        CreatedAt = DateTime.UtcNow,
        TotalSum = total,
        DeliveryType = deliveryType,
        DeliveryAddress = deliveryAddress,
        PickupPointId = pickupPointId,
        Status = OrderStatuses.Created,
        Items = lines.Select(x => new OrderItem
        {
            ProductId = x.Product.Id,
            Quantity = x.Quantity,
            PriceAtPurchase = x.Product.Price
        }).ToList()
    };

    foreach (var (product, quantity) in lines)
        product.StockQuantity -= quantity;

    db.Orders.Add(order);

    if (!dto.SingleProductId.HasValue)
        db.CartItems.RemoveRange(cartItems);

    await db.SaveChangesAsync();
    await transaction.CommitAsync();

    return Results.Ok(new
    {
        order.Id,
        order.TotalSum,
        order.Status
    });
}).RequireAuthorization();

app.MapGet("/api/orders/my", async (AppDbContext db, HttpContext ctx) =>
{
    var userId = GetUserId(ctx.User);

    var orders = await db.Orders
        .Include(x => x.PickupPoint)
        .Include(x => x.Items)
            .ThenInclude(x => x.Product)
        .Where(x => x.UserId == userId)
        .AsNoTracking()
        .ToListAsync();

    return Results.Ok(orders);
}).RequireAuthorization();

// Отзывы.

app.MapGet("/api/products/{productId:int}/reviews", async (
    AppDbContext db,
    int productId) =>
{
    var reviews = await db.Reviews
        .Include(x => x.User)
        .Where(x => x.ProductId == productId)
        .OrderByDescending(x => x.CreatedAt)
        .AsNoTracking()
        .ToListAsync();

    foreach (var review in reviews)
        review.UserLogin = review.User?.Login ?? "Пользователь";

    return Results.Ok(reviews);
});

app.MapPost("/api/reviews", async (
    AppDbContext db,
    HttpContext ctx,
    CreateReviewDto dto) =>
{
    if (dto.Rating is < 1 or > 5)
        return Results.BadRequest("Оценка должна быть от 1 до 5.");

    if (string.IsNullOrWhiteSpace(dto.Comment))
        return Results.BadRequest("Введите текст отзыва.");

    if (dto.Comment.Length > 2000)
        return Results.BadRequest("Отзыв не должен превышать 2000 символов.");

    if (!await db.Products.AnyAsync(x => x.Id == dto.ProductId))
        return Results.NotFound("Товар не найден.");

    var userId = GetUserId(ctx.User);

    if (await db.Reviews.AnyAsync(x =>
        x.UserId == userId && x.ProductId == dto.ProductId))
    {
        return Results.BadRequest("Вы уже оставили отзыв на этот товар.");
    }

    var review = new Review
    {
        ProductId = dto.ProductId,
        UserId = userId,
        UserLogin = GetLogin(ctx.User),
        Rating = dto.Rating,
        Comment = dto.Comment.Trim(),
        CreatedAt = DateTime.UtcNow
    };

    db.Reviews.Add(review);
    await db.SaveChangesAsync();
    return Results.Ok(review);
}).RequireAuthorization();

// Администрирование товаров.

app.MapPost("/api/admin/products", async (
    AppDbContext db,
    ProductWriteDto dto) =>
{
    var error = await ValidateProductAsync(db, dto);
    if (error != null)
        return Results.BadRequest(error);

    var product = new Product();
    ApplyProductDto(product, dto);

    db.Products.Add(product);
    await db.SaveChangesAsync();
    return Results.Ok(product);
}).RequireAuthorization(x => x.RequireRole("Admin"));

app.MapPut("/api/admin/products/{id:int}", async (
    AppDbContext db,
    int id,
    ProductWriteDto dto) =>
{
    var error = await ValidateProductAsync(db, dto);
    if (error != null)
        return Results.BadRequest(error);

    var product = await db.Products.FindAsync(id);
    if (product == null)
        return Results.NotFound();

    ApplyProductDto(product, dto);
    await db.SaveChangesAsync();
    return Results.Ok(product);
}).RequireAuthorization(x => x.RequireRole("Admin"));

// Администрирование категорий.

app.MapPost("/api/admin/categories", async (
    AppDbContext db,
    CategoryWriteDto dto) =>
{
    var name = dto.Name?.Trim() ?? string.Empty;

    if (string.IsNullOrWhiteSpace(name))
        return Results.BadRequest("Введите название категории.");

    if (await db.Categories.AnyAsync(x => x.Name == name))
        return Results.BadRequest("Такая категория уже существует.");

    var category = new Category { Name = name };
    db.Categories.Add(category);
    await db.SaveChangesAsync();
    return Results.Ok(category);
}).RequireAuthorization(x => x.RequireRole("Admin"));

app.MapPut("/api/admin/categories/{id:int}", async (
    AppDbContext db,
    int id,
    CategoryWriteDto dto) =>
{
    var category = await db.Categories.FindAsync(id);
    if (category == null)
        return Results.NotFound();

    var name = dto.Name?.Trim() ?? string.Empty;
    if (string.IsNullOrWhiteSpace(name))
        return Results.BadRequest("Введите название категории.");

    if (await db.Categories.AnyAsync(x => x.Id != id && x.Name == name))
        return Results.BadRequest("Такая категория уже существует.");

    category.Name = name;
    await db.SaveChangesAsync();
    return Results.Ok(category);
}).RequireAuthorization(x => x.RequireRole("Admin"));

// Администрирование ПВЗ.

app.MapPost("/api/admin/pickuppoints", async (
    AppDbContext db,
    PickupPointWriteDto dto) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name) ||
        string.IsNullOrWhiteSpace(dto.Address))
    {
        return Results.BadRequest("Заполните название и адрес ПВЗ.");
    }

    var point = new PickupPoint
    {
        Name = dto.Name.Trim(),
        Address = dto.Address.Trim(),
        IsActive = dto.IsActive
    };

    db.PickupPoints.Add(point);
    await db.SaveChangesAsync();
    return Results.Ok(point);
}).RequireAuthorization(x => x.RequireRole("Admin"));

app.MapPut("/api/admin/pickuppoints/{id:int}", async (
    AppDbContext db,
    int id,
    PickupPointWriteDto dto) =>
{
    var point = await db.PickupPoints.FindAsync(id);
    if (point == null)
        return Results.NotFound();

    if (string.IsNullOrWhiteSpace(dto.Name) ||
        string.IsNullOrWhiteSpace(dto.Address))
    {
        return Results.BadRequest("Заполните название и адрес ПВЗ.");
    }

    point.Name = dto.Name.Trim();
    point.Address = dto.Address.Trim();
    point.IsActive = dto.IsActive;

    await db.SaveChangesAsync();
    return Results.Ok(point);
}).RequireAuthorization(x => x.RequireRole("Admin"));

// Администрирование заказов и отзывов.

app.MapGet("/api/admin/orders", async (AppDbContext db) =>
{
    var orders = await db.Orders
        .Include(x => x.PickupPoint)
        .Include(x => x.Items)
            .ThenInclude(x => x.Product)
        .OrderByDescending(x => x.CreatedAt)
        .AsNoTracking()
        .ToListAsync();

    return Results.Ok(orders);
}).RequireAuthorization(x => x.RequireRole("Admin"));

app.MapPatch("/api/admin/orders/{id:int}/status", async (
    AppDbContext db,
    int id,
    UpdateOrderStatusDto dto) =>
{
    if (!OrderStatuses.All.Contains(dto.Status))
        return Results.BadRequest("Неизвестный статус заказа.");

    var order = await db.Orders.FindAsync(id);
    if (order == null)
        return Results.NotFound();

    order.Status = dto.Status;
    await db.SaveChangesAsync();
    return Results.Ok(order);
}).RequireAuthorization(x => x.RequireRole("Admin"));

app.MapDelete("/api/admin/reviews/{id:int}", async (
    AppDbContext db,
    int id) =>
{
    var review = await db.Reviews.FindAsync(id);
    if (review == null)
        return Results.NotFound();

    db.Reviews.Remove(review);
    await db.SaveChangesAsync();
    return Results.Ok();
}).RequireAuthorization(x => x.RequireRole("Admin"));

static int GetUserId(ClaimsPrincipal principal)
{
    var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
    return int.Parse(value!);
}

static string GetLogin(ClaimsPrincipal principal)
{
    return principal.FindFirstValue(ClaimTypes.Name) ?? "Пользователь";
}

static async Task<List<Product>> WithRatingsAsync(
    AppDbContext db,
    List<Product> products)
{
    if (products.Count == 0)
        return products;

    var ids = products.Select(x => x.Id).ToList();

    var ratings = await db.Reviews
        .Where(x => ids.Contains(x.ProductId))
        .GroupBy(x => x.ProductId)
        .Select(x => new
        {
            ProductId = x.Key,
            Average = x.Average(r => r.Rating)
        })
        .ToListAsync();

    foreach (var product in products)
    {
        var rating = ratings
            .FirstOrDefault(x => x.ProductId == product.Id);

        product.AverageRating = rating == null
            ? 0
            : Math.Round(rating.Average, 1);
    }

    return products;
}

static async Task<string?> ValidateProductAsync(
    AppDbContext db,
    ProductWriteDto dto)
{
    if (string.IsNullOrWhiteSpace(dto.Name))
        return "Введите название товара.";

    if (dto.Price < 0)
        return "Цена не может быть отрицательной.";

    if (dto.StockQuantity < 0)
        return "Остаток не может быть отрицательным.";

    if (!await db.Categories.AnyAsync(x => x.Id == dto.CategoryId))
        return "Указанная категория не существует.";

    return null;
}

static void ApplyProductDto(Product product, ProductWriteDto dto)
{
    product.Name = dto.Name.Trim();
    product.Description = dto.Description?.Trim() ?? string.Empty;
    product.Price = dto.Price;
    product.StockQuantity = dto.StockQuantity;
    product.UnitsPerPackage = string.IsNullOrWhiteSpace(dto.UnitsPerPackage)
        ? "1 шт."
        : dto.UnitsPerPackage.Trim();
    product.ImagePath = string.IsNullOrWhiteSpace(dto.ImagePath)
        ? "placeholder.png"
        : dto.ImagePath.Trim();
    product.IsAvailable = dto.IsAvailable;
    product.CategoryId = dto.CategoryId;
}

app.Lifetime.ApplicationStarted.Register(() =>
{
    Console.WriteLine("API READY: http://localhost:5100");
    Console.WriteLine("Swagger: http://localhost:5100/swagger/index.html");
});

try
{
    Console.WriteLine("Starting web host on http://localhost:5100 ...");

    // Явно задаём адрес независимо от профиля запуска Visual Studio.
    app.Run("http://localhost:5100");
}
catch (Exception ex)
{
    Console.WriteLine("========== WEB HOST STARTUP ERROR ==========");
    Console.WriteLine(ex.ToString());
    Console.WriteLine("============================================");
    throw;
}