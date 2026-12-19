using Marketplace.Core;
using System.Globalization;
using System.Net.Http;
using System.Windows;

namespace Marketplace.Wpf;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(
    object sender,
    RoutedEventArgs e)
    {
        RefreshUserInterface();

        TxtUserStatus.Text = "Ожидание API (до 10 секунд)...";

        bool apiAvailable = await ApiClient.Instance.WaitForApiAsync();

        if (!apiAvailable)
        {
            RefreshUserInterface();

            MessageBox.Show(
                "API не ответило в течение 10 секунд.\n\n" +
                "Убедитесь, что проект Marketplace.Api запущен и адрес " +
                "http://localhost:5100/swagger/index.html открывается в браузере.\n\n" +
                "После запуска API перезапустите WPF-приложение.",
                "API недоступно",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            return;
        }

        RefreshUserInterface();

        try
        {
            await LoadCategoriesAsync();
            await LoadProductsAsync();
        }
        catch (HttpRequestException)
        {
            MessageBox.Show(
                "Соединение с API было потеряно во время загрузки данных.\n" +
                "Проверьте, что Marketplace.Api продолжает работать.",
                "Ошибка подключения",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Не удалось загрузить начальные данные.\n\n" + ex.Message,
                "Ошибка загрузки",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async Task LoadCategoriesAsync()
    {
        var categories = await ApiClient.Instance.GetCategoriesAsync()
            ?? new List<Category>();

        categories.Insert(0, new Category
        {
            Id = 0,
            Name = "Все категории"
        });

        CmbCategories.ItemsSource = categories;
        CmbCategories.SelectedIndex = 0;
    }

    private async Task LoadProductsAsync()
    {
        try
        {
            var minPrice = ParseOptionalPrice(TxtMinPrice.Text);
            var maxPrice = ParseOptionalPrice(TxtMaxPrice.Text);

            if (minPrice == null &&
                !string.IsNullOrWhiteSpace(TxtMinPrice.Text))
            {
                MessageBox.Show("Некорректная минимальная цена.");
                return;
            }

            if (maxPrice == null &&
                !string.IsNullOrWhiteSpace(TxtMaxPrice.Text))
            {
                MessageBox.Show("Некорректная максимальная цена.");
                return;
            }

            int? categoryId = null;
            if (CmbCategories.SelectedItem is Category category &&
                category.Id > 0)
            {
                categoryId = category.Id;
            }

            LstProducts.ItemsSource =
                await ApiClient.Instance.GetProductsAsync(
                    TxtSearch.Text,
                    categoryId,
                    minPrice,
                    maxPrice)
                ?? new List<Product>();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Не удалось загрузить каталог. Проверьте запуск API.\n" +
                ex.Message,
                "Ошибка");
        }
    }

    private async void BtnApplyFilter_Click(
        object sender,
        RoutedEventArgs e)
        => await LoadProductsAsync();

    private async void BtnResetFilter_Click(
        object sender,
        RoutedEventArgs e)
    {
        TxtSearch.Clear();
        TxtMinPrice.Clear();
        TxtMaxPrice.Clear();
        CmbCategories.SelectedIndex = 0;
        await LoadProductsAsync();
    }

    private async void BtnAddToCart_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (!EnsureAuthorized() ||
            ((FrameworkElement)sender).Tag is not Product product)
            return;

        if (!CanBuy(product))
            return;

        try
        {
            if (await ApiClient.Instance.AddToCartAsync(product.Id))
            {
                MessageBox.Show("Товар добавлен в корзину.");
            }
            else
            {
                MessageBox.Show(
                    "Не удалось добавить товар. Проверьте остаток на складе.");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private void BtnBuyNow_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (!EnsureAuthorized() ||
            ((FrameworkElement)sender).Tag is not Product product)
            return;

        if (!CanBuy(product))
            return;

        var window = new CartWindow(product) { Owner = this };

        if (window.ShowDialog() == true)
            _ = LoadProductsAsync();
    }

    private async void BtnAddFavorite_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (!EnsureAuthorized() ||
            ((FrameworkElement)sender).Tag is not Product product)
            return;

        try
        {
            if (await ApiClient.Instance.AddFavoriteAsync(product.Id))
                MessageBox.Show("Товар добавлен в избранное.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private void BtnCart_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureAuthorized())
            return;

        var window = new CartWindow { Owner = this };
        if (window.ShowDialog() == true)
            _ = LoadProductsAsync();
    }

    private void BtnOrders_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureAuthorized())
            return;

        new OrderHistoryWindow { Owner = this }.ShowDialog();
    }

    private void BtnFavorites_Click(object sender, RoutedEventArgs e)
    {
        if (!EnsureAuthorized())
            return;

        new FavoritesWindow { Owner = this }.ShowDialog();
    }

    private async void BtnReviews_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is not Product product)
            return;

        new ReviewsWindow(product.Id, product.Name)
        {
            Owner = this
        }.ShowDialog();

        await LoadProductsAsync();
    }

    private void BtnAdmin_Click(object sender, RoutedEventArgs e)
    {
        new AdminWindow { Owner = this }.ShowDialog();
        _ = LoadProductsAsync();
    }

    private async void BtnLogin_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (ApiClient.Instance.UserRole != "Guest")
        {
            ApiClient.Instance.Logout();
            RefreshUserInterface();
            return;
        }

        var window = new LoginWindow { Owner = this };

        if (window.ShowDialog() == true)
        {
            RefreshUserInterface();
            await LoadProductsAsync();
        }
    }

    private bool EnsureAuthorized()
    {
        if (ApiClient.Instance.UserRole != "Guest")
            return true;

        MessageBox.Show("Сначала войдите в аккаунт или зарегистрируйтесь.");
        return false;
    }

    private static bool CanBuy(Product product)
    {
        if (product.IsAvailable && product.StockQuantity > 0)
            return true;

        MessageBox.Show("Товар сейчас недоступен для покупки.");
        return false;
    }

    private void RefreshUserInterface()
    {
        TxtUserStatus.Text =
            $"{ApiClient.Instance.UserLogin} ({ApiClient.Instance.UserRole})";

        BtnLogin.Content = ApiClient.Instance.UserRole == "Guest"
            ? "Войти"
            : "Выйти";

        BtnAdmin.Visibility = ApiClient.Instance.UserRole == "Admin"
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private static decimal? ParseOptionalPrice(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        if (decimal.TryParse(
                text,
                NumberStyles.Number,
                CultureInfo.CurrentCulture,
                out var value) ||
            decimal.TryParse(
                text,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out value))
        {
            return value;
        }

        return null;
    }
}