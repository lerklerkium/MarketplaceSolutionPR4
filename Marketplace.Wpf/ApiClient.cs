using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Marketplace.Core;

namespace Marketplace.Wpf;

public class ApiClient
{
    public static readonly ApiClient Instance = new();
    private readonly HttpClient _http = new() { BaseAddress = new Uri("http://localhost:5100/") };

    public string Token { get; private set; } = string.Empty;
    public string UserRole { get; set; } = "Guest";
    public string UserLogin { get; set; } = "Гость";

    public void SetAuth(AuthResponseDto auth)
    {
        Token = auth.Token;
        UserRole = auth.Role;
        UserLogin = auth.Login;
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
    }

    public async Task<List<Product>?> GetProductsAsync(string? search = null, int? categoryId = null)
    {
        var queryParams = new List<string>();

        if (!string.IsNullOrWhiteSpace(search))
            queryParams.Add($"search={Uri.EscapeDataString(search)}");

        if (categoryId.HasValue && categoryId.Value > 0)
            queryParams.Add($"categoryId={categoryId.Value}");

        string url = "api/products";
        if (queryParams.Count > 0)
            url += "?" + string.Join("&", queryParams);

        return await _http.GetFromJsonAsync<List<Product>>(url);
    }

    public async Task<List<Category>?> GetCategoriesAsync()
        => await _http.GetFromJsonAsync<List<Category>>("api/categories");

    public async Task<List<PickupPoint>?> GetPickupPointsAsync()
        => await _http.GetFromJsonAsync<List<PickupPoint>>("api/pickuppoints");

    public async Task<bool> AddToCartAsync(int productId, int quantity = 1)
    {
        var res = await _http.PostAsJsonAsync("api/cart", new AddToCartDto(productId, quantity));
        return res.IsSuccessStatusCode;
    }

    public async Task<List<CartItem>?> GetCartAsync()
        => await _http.GetFromJsonAsync<List<CartItem>>("api/cart");

    public async Task<HttpResponseMessage> CreateOrderAsync(CreateOrderDto dto)
        => await _http.PostAsJsonAsync("api/orders", dto);

    public async Task<AuthResponseDto?> LoginAsync(string login, string password)
    {
        var res = await _http.PostAsJsonAsync("api/auth/login", new LoginDto(login, password));
        if (!res.IsSuccessStatusCode) return null;
        return await res.Content.ReadFromJsonAsync<AuthResponseDto>();
    }

    public async Task<bool> RemoveFromCartAsync(int cartItemId)
    {
        var res = await _http.DeleteAsync($"api/cart/{cartItemId}");
        return res.IsSuccessStatusCode;
    }

    public async Task<List<Order>?> GetMyOrdersAsync()
    => await _http.GetFromJsonAsync<List<Order>>("api/orders/my");

    public async Task<List<Favorite>?> GetFavoritesAsync()
        => await _http.GetFromJsonAsync<List<Favorite>>("api/favorites");

    public async Task<bool> AddFavoriteAsync(int productId)
        => (await _http.PostAsync($"api/favorites/{productId}", null)).IsSuccessStatusCode;

    public async Task<bool> RemoveFavoriteAsync(int productId)
        => (await _http.DeleteAsync($"api/favorites/{productId}")).IsSuccessStatusCode;

    public async Task<List<Review>?> GetReviewsAsync(int productId)
        => await _http.GetFromJsonAsync<List<Review>>($"api/products/{productId}/reviews");

    public async Task<bool> AddReviewAsync(CreateReviewDto dto)
        => (await _http.PostAsJsonAsync("api/reviews", dto)).IsSuccessStatusCode;

    public async Task<List<Order>?> GetAllOrdersAdminAsync()
        => await _http.GetFromJsonAsync<List<Order>>("api/admin/orders");

    public async Task<bool> UpdateOrderStatusAdminAsync(int orderId, string status)
        => (await _http.PatchAsync($"api/admin/orders/{orderId}/status?status={status}", null)).IsSuccessStatusCode;

    public async Task<bool> CreateProductAdminAsync(CreateProductDto dto)
        => (await _http.PostAsJsonAsync("api/admin/products", dto)).IsSuccessStatusCode;

    public async Task<bool> DeleteReviewAdminAsync(int reviewId)
        => (await _http.DeleteAsync($"api/admin/reviews/{reviewId}")).IsSuccessStatusCode;
}