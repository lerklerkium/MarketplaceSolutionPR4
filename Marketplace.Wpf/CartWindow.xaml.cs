using System.Windows;
using System.Windows.Controls;
using Marketplace.Core;

namespace Marketplace.Wpf;

public partial class CartWindow : Window
{
    private List<CartItem> _cartItems = new();
    private decimal _totalSum = 0;

    public CartWindow()
    {
        InitializeComponent();
        LoadCartData();
    }

    private async void LoadCartData()
    {
        _cartItems = await ApiClient.Instance.GetCartAsync() ?? new List<CartItem>();
        LstCart.ItemsSource = _cartItems;

        _totalSum = _cartItems.Sum(i => (i.Product?.Price ?? 0) * i.Quantity);
        TxtTotalSum.Text = $"Итого к оплате: {_totalSum:N0} руб.";

        var points = await ApiClient.Instance.GetPickupPointsAsync();
        CmbPickupPoints.ItemsSource = points;
        if (points?.Count > 0) CmbPickupPoints.SelectedIndex = 0;

        UpdateDeliveryRules();
    }

    private void UpdateDeliveryRules()
    {
        // если сумма <= 600 руб курьер недоступен
        if (_totalSum <= 600)
        {
            RbCourier.IsEnabled = false;
            RbPickup.IsChecked = true;
            TxtDeliveryWarning.Visibility = Visibility.Visible;
        }
        else
        {
            RbCourier.IsEnabled = true;
            TxtDeliveryWarning.Visibility = Visibility.Collapsed;
        }
    }

    private void DeliveryType_Changed(object sender, RoutedEventArgs e)
    {
        if (CmbPickupPoints == null || TxtAddress == null) return;

        bool isPickup = RbPickup.IsChecked == true;
        CmbPickupPoints.IsEnabled = isPickup;
        TxtAddress.IsEnabled = !isPickup;
    }

    private async void BtnRemove_Click(object sender, RoutedEventArgs e)
    {
        int cartItemId = (int)((FrameworkElement)sender).Tag;
        await ApiClient.Instance.RemoveFromCartAsync(cartItemId);
        LoadCartData();
    }

    private async void BtnCheckout_Click(object sender, RoutedEventArgs e)
    {
        if (!_cartItems.Any())
        {
            MessageBox.Show("Корзина пуста!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string deliveryType = RbPickup.IsChecked == true ? "PickupPoint" : "Courier";
        string? address = isPickup() ? null : TxtAddress.Text;
        int? pickupPointId = isPickup() ? (int?)CmbPickupPoints.SelectedValue : null;

        if (!isPickup() && string.IsNullOrWhiteSpace(address))
        {
            MessageBox.Show("Укажите адрес доставки!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dto = new CreateOrderDto(deliveryType, address, pickupPointId, null);
        var response = await ApiClient.Instance.CreateOrderAsync(dto);

        if (response.IsSuccessStatusCode)
        {
            MessageBox.Show("Заказ успешно оформлен!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
            Close();
        }
        else
        {
            string err = await response.Content.ReadAsStringAsync();
            MessageBox.Show($"Ошибка оформления: {err}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        bool isPickup() => RbPickup.IsChecked == true;
    }
}