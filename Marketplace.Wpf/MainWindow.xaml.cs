using System.Windows;

namespace Marketplace.Wpf;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        LoadData();
    }

    private async void LoadData()
    {
        var products = await ApiClient.Instance.GetProductsAsync();
        LstProducts.ItemsSource = products;

        var categories = await ApiClient.Instance.GetCategoriesAsync();
        CmbCategories.ItemsSource = categories;

        TxtUserStatus.Text = $"Вы вошли как: {ApiClient.Instance.UserLogin} ({ApiClient.Instance.UserRole})";
        BtnAdmin.Visibility = ApiClient.Instance.UserRole == "Admin" ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void BtnSearch_Click(object sender, RoutedEventArgs e)
    {
        int? categoryId = CmbCategories.SelectedValue as int?;
        LstProducts.ItemsSource = await ApiClient.Instance.GetProductsAsync(TxtSearch.Text, categoryId);
    }

    private async void CmbCategories_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        int? categoryId = CmbCategories.SelectedValue as int?;
        LstProducts.ItemsSource = await ApiClient.Instance.GetProductsAsync(TxtSearch.Text, categoryId);
    }

    private async void BtnAddToCart_Click(object sender, RoutedEventArgs e)
    {
        if (ApiClient.Instance.UserRole == "Guest")
        {
            MessageBox.Show("Для добавления товаров в корзину необходимо авторизоваться!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int productId = (int)((FrameworkElement)sender).Tag;
        bool success = await ApiClient.Instance.AddToCartAsync(productId);
        if (success)
            MessageBox.Show("Товар успешно добавлен в корзину!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnCart_Click(object sender, RoutedEventArgs e)
    {
        if (ApiClient.Instance.UserRole == "Guest")
        {
            MessageBox.Show("Корзина доступна только авторизованным пользователям!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        new CartWindow { Owner = this }.ShowDialog();
    }

    private void BtnOrders_Click(object sender, RoutedEventArgs e)
    {
        if (ApiClient.Instance.UserRole == "Guest")
        {
            MessageBox.Show("Авторизуйтесь для просмотра истории заказов!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        new OrderHistoryWindow { Owner = this }.ShowDialog();
    }

    private void BtnFavorites_Click(object sender, RoutedEventArgs e)
    {
        if (ApiClient.Instance.UserRole == "Guest")
        {
            MessageBox.Show("Избранное доступно только авторизованным пользователям!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        new FavoritesWindow { Owner = this }.ShowDialog();
    }

    private async void BtnAddFavorite_Click(object sender, RoutedEventArgs e)
    {
        if (ApiClient.Instance.UserRole == "Guest")
        {
            MessageBox.Show("Для добавления в избранное авторизуйтесь!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int productId = (int)((FrameworkElement)sender).Tag;
        bool success = await ApiClient.Instance.AddFavoriteAsync(productId);
        if (success)
            MessageBox.Show("Товар добавлен в избранное!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void BtnReviews_Click(object sender, RoutedEventArgs e)
    {
        var product = (Marketplace.Core.Product)((FrameworkElement)sender).Tag;
        new ReviewsWindow(product.Id, product.Name) { Owner = this }.ShowDialog();
    }

    private void BtnAdmin_Click(object sender, RoutedEventArgs e)
    {
        new AdminWindow { Owner = this }.ShowDialog();
    }

    private void BtnLogin_Click(object sender, RoutedEventArgs e)
    {
        if (ApiClient.Instance.UserRole != "Guest")
        {
            ApiClient.Instance.UserRole = "Guest";
            ApiClient.Instance.UserLogin = "Гость";
            TxtUserStatus.Text = "Вы вошли как: Гость";
            BtnLogin.Content = "Войти";
            BtnAdmin.Visibility = Visibility.Collapsed;
            MessageBox.Show("Вы успешно вышли из аккаунта.", "Выход", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var loginWindow = new LoginWindow { Owner = this };
        if (loginWindow.ShowDialog() == true)
        {
            TxtUserStatus.Text = $"Вы вошли как: {ApiClient.Instance.UserLogin} ({ApiClient.Instance.UserRole})";
            BtnLogin.Content = "Выйти";
            BtnAdmin.Visibility = ApiClient.Instance.UserRole == "Admin" ? Visibility.Visible : Visibility.Collapsed;
            MessageBox.Show($"Добро пожаловать, {ApiClient.Instance.UserLogin}!", "Успешный вход", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
