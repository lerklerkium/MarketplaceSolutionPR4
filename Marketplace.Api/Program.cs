using Marketplace.Api.Data;
using Marketplace.Api.Services;
using Marketplace.Core;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
{
    options.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseInMemoryDatabase("MarketplaceDb"));
// добавить nuget Microsoft.EntityFrameworkCore.SqlServer
// поменять на подключение ниже
// builder.Services.AddDbContext<AppDbContext>(options =>
// options.UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=MarketplaceDb;Trusted_Connection=True;TrustServerCertificate=True;"));

var jwtSecret = "MARKETPLACE_SUPER_SECRET_JWT_KEY_9999999!";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddSingleton<JwtService>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Marketplace API", Version = "v1" });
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
        { new OpenApiSecuritySchemeReference("Bearer"), new List<string>() }
    });
});

var app = builder.Build();

// инициализация админа и товаров
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    if (!db.Users.Any(u => u.Role == "Admin"))
    {
        db.Users.Add(new User
        {
            Login = "admin",
            PasswordHash = PasswordHasher.HashPassword("admin123"),
            Role = "Admin",
            FullName = "Главный Администратор"
        });
        db.Products.AddRange(
            new Product { Name = "Беспроводные Наушники", Description = "Отличный звук", Price = 2500, StockQuantity = 10, CategoryId = 1 },
            new Product { Name = "Футболка C# Developer", Description = "100% Хлопок", Price = 550, StockQuantity = 20, CategoryId = 2 },
            new Product { Name = "Книга: Рефакторинг Фаулера", Description = "Классика программирования", Price = 1200, StockQuantity = 5, CategoryId = 3 }
        );
        db.SaveChanges();
    }
}

app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

app.MapPost("/api/auth/register", async (AppDbContext db, RegisterDto dto) =>
{
    if (await db.Users.AnyAsync(u => u.Login == dto.Login))
        return Results.BadRequest("Пользователь с таким логином уже существует");

    var user = new User
    {
        Login = dto.Login,
        PasswordHash = PasswordHasher.HashPassword(dto.Password),
        FullName = dto.FullName,
        Role = "User"
    };
    db.Users.Add(user);
    await db.SaveChangesAsync();
    return Results.Ok("Успешная регистрация");
});

app.MapPost("/api/auth/login", async (AppDbContext db, JwtService jwt, LoginDto dto) =>
{
    var user = await db.Users.FirstOrDefaultAsync(u => u.Login == dto.Login);
    if (user == null || !PasswordHasher.VerifyPassword(dto.Password, user.PasswordHash))
        return Results.Unauthorized();

    var token = jwt.GenerateToken(user);
    return Results.Ok(new AuthResponseDto(token, user.Role, user.Login, user.Id));
});

app.MapGet("/api/products", async (AppDbContext db, string? search, int? categoryId, decimal? maxPrice) =>
{
    var query = db.Products.Include(p => p.Category).Where(p => p.IsAvailable);

    if (!string.IsNullOrWhiteSpace(search))
        query = query.Where(p => p.Name.ToLower().Contains(search.ToLower()));
    if (categoryId.HasValue)
        query = query.Where(p => p.CategoryId == categoryId.Value);
    if (maxPrice.HasValue)
        query = query.Where(p => p.Price <= maxPrice.Value);

    return Results.Ok(await query.ToListAsync());
});

app.MapGet("/api/categories", async (AppDbContext db) => Results.Ok(await db.Categories.ToListAsync()));
app.MapGet("/api/pickuppoints", async (AppDbContext db) => Results.Ok(await db.PickupPoints.ToListAsync()));

app.MapPost("/api/cart", async (AppDbContext db, HttpContext ctx, AddToCartDto dto) =>
{
    int userId = int.Parse(ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    var item = await db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == dto.ProductId);
    if (item != null)
        item.Quantity += dto.Quantity;
    else
        db.CartItems.Add(new CartItem { UserId = userId, ProductId = dto.ProductId, Quantity = dto.Quantity });

    await db.SaveChangesAsync();
    return Results.Ok();
}).RequireAuthorization();

app.MapGet("/api/cart", async (AppDbContext db, HttpContext ctx) =>
{
    int userId = int.Parse(ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    var cart = await db.CartItems.Include(c => c.Product).Where(c => c.UserId == userId).ToListAsync();
    return Results.Ok(cart);
}).RequireAuthorization();

app.MapDelete("/api/cart/{id}", async (AppDbContext db, int id) =>
{
    var item = await db.CartItems.FindAsync(id);
    if (item != null) { db.CartItems.Remove(item); await db.SaveChangesAsync(); }
    return Results.Ok();
}).RequireAuthorization();

app.MapPost("/api/orders", async (AppDbContext db, HttpContext ctx, CreateOrderDto dto) =>
{
    int userId = int.Parse(ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);

    List<CartItem> itemsToOrder;
    if (dto.SingleProductId.HasValue)
    {
        var product = await db.Products.FindAsync(dto.SingleProductId.Value);
        if (product == null) return Results.NotFound("Товар не найден");
        itemsToOrder = new List<CartItem> { new CartItem { ProductId = product.Id, Product = product, Quantity = 1 } };
    }
    else
    {
        itemsToOrder = await db.CartItems.Include(c => c.Product).Where(c => c.UserId == userId).ToListAsync();
        if (!itemsToOrder.Any()) return Results.BadRequest("Корзина пуста");
    }

    decimal totalSum = itemsToOrder.Sum(i => i.Product!.Price * i.Quantity);

    if (dto.DeliveryType == "Courier" && totalSum <= 600)
    {
        return Results.BadRequest("Курьерская доставка доступна только для заказов на сумму более 600 рублей!");
    }

    // адрес доставки
    string finalAddress = dto.DeliveryAddress ?? "";
    if (dto.DeliveryType == "PickupPoint" && dto.PickupPointId.HasValue)
    {
        var point = await db.PickupPoints.FindAsync(dto.PickupPointId.Value);
        if (point != null)
        {
            finalAddress = $"ПВЗ: {point.Name} ({point.Address})";
        }
    }

    var order = new Order
    {
        UserId = userId,
        TotalSum = totalSum,
        DeliveryType = dto.DeliveryType == "Courier" ? "Курьер" : "Самовывоз",
        DeliveryAddress = finalAddress,
        PickupPointId = dto.PickupPointId,
        Status = "Processing",
        Items = itemsToOrder.Select(i => new OrderItem
        {
            ProductId = i.ProductId,
            Quantity = i.Quantity,
            PriceAtPurchase = i.Product!.Price
        }).ToList()
    };

    db.Orders.Add(order);

    if (!dto.SingleProductId.HasValue)
        db.CartItems.RemoveRange(itemsToOrder);

    await db.SaveChangesAsync();
    return Results.Ok(order);
}).RequireAuthorization();

app.MapGet("/api/orders/my", async (AppDbContext db, HttpContext ctx) =>
{
    int userId = int.Parse(ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    var orders = await db.Orders.Include(o => o.Items).ThenInclude(i => i.Product).Where(o => o.UserId == userId).ToListAsync();
    return Results.Ok(orders);
}).RequireAuthorization();

app.MapPost("/api/admin/products", async (AppDbContext db, CreateProductDto dto) =>
{
    var p = new Product
    {
        Name = dto.Name,
        Description = dto.Description,
        Price = dto.Price,
        StockQuantity = dto.StockQuantity,
        UnitsPerPackage = dto.UnitsPerPackage,
        CategoryId = dto.CategoryId
    };
    db.Products.Add(p);
    await db.SaveChangesAsync();
    return Results.Ok(p);
}).RequireAuthorization(p => p.RequireRole("Admin"));

app.MapGet("/api/admin/orders", async (AppDbContext db) =>
    Results.Ok(await db.Orders.Include(o => o.Items).ThenInclude(i => i.Product).ToListAsync())
).RequireAuthorization(p => p.RequireRole("Admin"));

app.MapPatch("/api/admin/orders/{id}/status", async (AppDbContext db, int id, string status) =>
{
    var order = await db.Orders.FindAsync(id);
    if (order == null) return Results.NotFound();
    order.Status = status;
    await db.SaveChangesAsync();
    return Results.Ok(order);
}).RequireAuthorization(p => p.RequireRole("Admin"));

app.MapPost("/api/favorites/{productId}", async (AppDbContext db, HttpContext ctx, int productId) =>
{
    int userId = int.Parse(ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    if (!await db.Favorites.AnyAsync(f => f.UserId == userId && f.ProductId == productId))
    {
        db.Favorites.Add(new Favorite { UserId = userId, ProductId = productId });
        await db.SaveChangesAsync();
    }
    return Results.Ok();
}).RequireAuthorization();

app.MapGet("/api/favorites", async (AppDbContext db, HttpContext ctx) =>
{
    int userId = int.Parse(ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    var favorites = await db.Favorites.Include(f => f.Product).Where(f => f.UserId == userId).ToListAsync();
    return Results.Ok(favorites);
}).RequireAuthorization();

app.MapDelete("/api/favorites/{productId}", async (AppDbContext db, HttpContext ctx, int productId) =>
{
    int userId = int.Parse(ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    var fav = await db.Favorites.FirstOrDefaultAsync(f => f.UserId == userId && f.ProductId == productId);
    if (fav != null)
    {
        db.Favorites.Remove(fav);
        await db.SaveChangesAsync();
    }
    return Results.Ok();
}).RequireAuthorization();

app.MapGet("/api/products/{productId}/reviews", async (AppDbContext db, int productId) =>
{
    var reviews = await db.Reviews.Where(r => r.ProductId == productId).OrderByDescending(r => r.CreatedAt).ToListAsync();
    return Results.Ok(reviews);
});

app.MapPost("/api/reviews", async (AppDbContext db, HttpContext ctx, CreateReviewDto dto) =>
{
    int userId = int.Parse(ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
    string userLogin = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Name)!.Value;

    var review = new Review
    {
        ProductId = dto.ProductId,
        UserId = userId,
        UserLogin = userLogin,
        Rating = dto.Rating,
        Comment = dto.Comment,
        CreatedAt = DateTime.UtcNow
    };
    db.Reviews.Add(review);

    var product = await db.Products.FindAsync(dto.ProductId);
    if (product != null)
    {
        var allRatings = await db.Reviews.Where(r => r.ProductId == dto.ProductId).Select(r => r.Rating).ToListAsync();
        allRatings.Add(dto.Rating);
        product.AverageRating = Math.Round(allRatings.Average(), 1);
    }

    await db.SaveChangesAsync();
    return Results.Ok(review);
}).RequireAuthorization();

app.MapDelete("/api/admin/reviews/{id}", async (AppDbContext db, int id) =>
{
    var review = await db.Reviews.FindAsync(id);
    if (review == null) return Results.NotFound();

    int productId = review.ProductId;
    db.Reviews.Remove(review);
    await db.SaveChangesAsync();

    var product = await db.Products.FindAsync(productId);
    if (product != null)
    {
        var remainingRatings = await db.Reviews.Where(r => r.ProductId == productId).Select(r => r.Rating).ToListAsync();
        product.AverageRating = remainingRatings.Any() ? Math.Round(remainingRatings.Average(), 1) : 0.0;
        await db.SaveChangesAsync();
    }

    return Results.Ok();
}).RequireAuthorization(p => p.RequireRole("Admin"));

app.Run();