using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Marketplace.Core;

namespace Marketplace.Wpf;

public class ApiClient
{
    public static readonly ApiClient Instance = new();

    private readonly HttpClient _http = new()
    {
        BaseAddress = new Uri("http://localhost:5100/")
    };

    public string UserRole { get; private set; } = "Guest";
    public string UserLogin { get; private set; } = "Гость";
    public int UserId { get; private set; }

    public void SetAuth(AuthResponseDto auth)
    {
        UserRole = auth.Role;
        UserLogin = auth.Login;
        UserId = auth.UserId;
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", auth.Token);
    }

    public void Logout()
    {
        UserRole = "Guest";
        UserLogin = "Гость";
        UserId = 0;
        _http.DefaultRequestHeaders.Authorization = null;
    }

    /// <summary>
    /// Ожидает запуска API не более 10 секунд.
    /// Возвращает true, если API успешно ответило.
    /// </summary>
    public async Task<bool> WaitForApiAsync()
    {
        const int retryDelayMilliseconds = 500;

        using var cancellationSource = new CancellationTokenSource(
            TimeSpan.FromSeconds(10));

        while (true)
        {
            try
            {
                // Публичный endpoint, авторизация для него не требуется.
                using var response = await _http.GetAsync(
                    "api/categories",
                    cancellationSource.Token);

                if (response.IsSuccessStatusCode)
                    return true;
            }
            catch (HttpRequestException)
            {
                // API ещё не запущено или порт пока недоступен.
                // Через 500 мс будет выполнена следующая попытка.
            }
            catch (OperationCanceledException)
            {
                if (cancellationSource.IsCancellationRequested)
                    return false;
            }

            try
            {
                await Task.Delay(
                    retryDelayMilliseconds,
                    cancellationSource.Token);
            }
            catch (OperationCanceledException)
            {
                // Истекли общие 10 секунд ожидания.
                return false;
            }
        }
    }

    public async Task<AuthResponseDto?> LoginAsync(
        string login,
        string password)
    {
        var response = await _http.PostAsJsonAsync(
            "api/auth/login",
            new LoginDto(login, password));

        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<AuthResponseDto>()
            : null;
    }

    public Task<HttpResponseMessage> RegisterAsync(RegisterDto dto)
        => _http.PostAsJsonAsync("api/auth/register", dto);

    public async Task<List<Product>?> GetProductsAsync(
        string? search = null,
        int? categoryId = null,
        decimal? minPrice = null,
        decimal? maxPrice = null)
    {
        var parameters = new List<string>();

        if (!string.IsNullOrWhiteSpace(search))
            parameters.Add($"search={Uri.EscapeDataString(search)}");

        if (categoryId.HasValue && categoryId.Value > 0)
            parameters.Add($"categoryId={categoryId.Value}");

        if (minPrice.HasValue)
        {
            parameters.Add(
                "minPrice=" + minPrice.Value.ToString(
                    CultureInfo.InvariantCulture));
        }

        if (maxPrice.HasValue)
        {
            parameters.Add(
                "maxPrice=" + maxPrice.Value.ToString(
                    CultureInfo.InvariantCulture));
        }

        var url = "api/products";
        if (parameters.Count > 0)
            url += "?" + string.Join("&", parameters);

        return await _http.GetFromJsonAsync<List<Product>>(url);
    }

    public async Task<List<Category>?> GetCategoriesAsync()
        => await _http.GetFromJsonAsync<List<Category>>("api/categories");

    public async Task<List<PickupPoint>?> GetPickupPointsAsync()
        => await _http.GetFromJsonAsync<List<PickupPoint>>(
            "api/pickuppoints");

    public async Task<bool> AddToCartAsync(int productId, int quantity = 1)
        => (await _http.PostAsJsonAsync(
            "api/cart",
            new AddToCartDto(productId, quantity))).IsSuccessStatusCode;

    public async Task<List<CartItem>?> GetCartAsync()
        => await _http.GetFromJsonAsync<List<CartItem>>("api/cart");

    public async Task<HttpResponseMessage> UpdateCartQuantityAsync(
        int cartItemId,
        int quantity)
        => await _http.PatchAsJsonAsync(
            $"api/cart/{cartItemId}",
            new UpdateCartItemDto(quantity));

    public async Task<bool> RemoveFromCartAsync(int cartItemId)
        => (await _http.DeleteAsync(
            $"api/cart/{cartItemId}")).IsSuccessStatusCode;

    public Task<HttpResponseMessage> CreateOrderAsync(CreateOrderDto dto)
        => _http.PostAsJsonAsync("api/orders", dto);

    public async Task<List<Order>?> GetMyOrdersAsync()
        => await _http.GetFromJsonAsync<List<Order>>("api/orders/my");

    public async Task<List<Favorite>?> GetFavoritesAsync()
        => await _http.GetFromJsonAsync<List<Favorite>>("api/favorites");

    public async Task<bool> AddFavoriteAsync(int productId)
        => (await _http.PostAsync(
            $"api/favorites/{productId}",
            null)).IsSuccessStatusCode;

    public async Task<bool> RemoveFavoriteAsync(int productId)
        => (await _http.DeleteAsync(
            $"api/favorites/{productId}")).IsSuccessStatusCode;

    public async Task<List<Review>?> GetReviewsAsync(int productId)
        => await _http.GetFromJsonAsync<List<Review>>(
            $"api/products/{productId}/reviews");

    public async Task<HttpResponseMessage> AddReviewAsync(
        CreateReviewDto dto)
        => await _http.PostAsJsonAsync("api/reviews", dto);

    public async Task<List<Order>?> GetAllOrdersAdminAsync()
        => await _http.GetFromJsonAsync<List<Order>>("api/admin/orders");

    public async Task<bool> UpdateOrderStatusAdminAsync(
        int orderId,
        string status)
        => (await _http.PatchAsJsonAsync(
            $"api/admin/orders/{orderId}/status",
            new UpdateOrderStatusDto(status))).IsSuccessStatusCode;

    public async Task<HttpResponseMessage> CreateProductAdminAsync(
        ProductWriteDto dto)
        => await _http.PostAsJsonAsync("api/admin/products", dto);

    public async Task<HttpResponseMessage> UpdateProductAdminAsync(
        int productId,
        ProductWriteDto dto)
        => await _http.PutAsJsonAsync(
            $"api/admin/products/{productId}",
            dto);

    public async Task<bool> CreateCategoryAdminAsync(string name)
        => (await _http.PostAsJsonAsync(
            "api/admin/categories",
            new CategoryWriteDto(name))).IsSuccessStatusCode;

    public async Task<bool> UpdateCategoryAdminAsync(
        int id,
        string name)
        => (await _http.PutAsJsonAsync(
            $"api/admin/categories/{id}",
            new CategoryWriteDto(name))).IsSuccessStatusCode;

    public async Task<bool> CreatePickupPointAdminAsync(
        PickupPointWriteDto dto)
        => (await _http.PostAsJsonAsync(
            "api/admin/pickuppoints",
            dto)).IsSuccessStatusCode;

    public async Task<bool> UpdatePickupPointAdminAsync(
        int id,
        PickupPointWriteDto dto)
        => (await _http.PutAsJsonAsync(
            $"api/admin/pickuppoints/{id}",
            dto)).IsSuccessStatusCode;

    public async Task<bool> DeleteReviewAdminAsync(int reviewId)
        => (await _http.DeleteAsync(
            $"api/admin/reviews/{reviewId}")).IsSuccessStatusCode;
}