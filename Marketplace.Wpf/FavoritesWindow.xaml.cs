using System.Windows;
using Marketplace.Core;

namespace Marketplace.Wpf;

public partial class FavoritesWindow : Window
{
    public FavoritesWindow()
    {
        InitializeComponent();
        LoadFavorites();
    }

    private async void LoadFavorites()
    {
        var favorites = await ApiClient.Instance.GetFavoritesAsync();
        LstFavorites.ItemsSource = favorites;
    }

    private async void BtnMoveToCart_Click(object sender, RoutedEventArgs e)
    {
        int productId = (int)((FrameworkElement)sender).Tag;

        // перенос в корзину = добавление в корзину + удаление из избранного
        bool added = await ApiClient.Instance.AddToCartAsync(productId);
        if (added)
        {
            await ApiClient.Instance.RemoveFavoriteAsync(productId);
            MessageBox.Show("Товар перенесен в корзину!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
            LoadFavorites();
        }
    }

    private async void BtnRemoveFavorite_Click(object sender, RoutedEventArgs e)
    {
        int productId = (int)((FrameworkElement)sender).Tag;
        await ApiClient.Instance.RemoveFavoriteAsync(productId);
        LoadFavorites();
    }
}