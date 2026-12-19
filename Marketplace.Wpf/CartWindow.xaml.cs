using System.Windows;
using System.Windows.Controls;
using Marketplace.Core;

namespace Marketplace.Wpf;

public partial class CartWindow : Window
{
    private readonly Product? _singleProduct;
    private List<CartItem> _items = new();
    private decimal _totalSum;

    public CartWindow() : this(null)
    {
    }

    public CartWindow(Product? singleProduct)
    {
        InitializeComponent();
        _singleProduct = singleProduct;

        if (_singleProduct != null)
            TxtTitle.Text = $"ПОКУПКА: {_singleProduct.Name}";

        Loaded += CartWindow_Loaded;
    }

    private async void CartWindow_Loaded(
        object sender,
        RoutedEventArgs e)
        => await LoadDataAsync();

    private async Task LoadDataAsync()
    {
        try
        {
            if (_singleProduct != null)
            {
                _items = new List<CartItem>
                {
                    new()
                    {
                        ProductId = _singleProduct.Id,
                        Product = _singleProduct,
                        Quantity = 1
                    }
                };
            }
            else
            {
                _items = await ApiClient.Instance.GetCartAsync()
                    ?? new List<CartItem>();
            }

            var points = await ApiClient.Instance.GetPickupPointsAsync()
                ?? new List<PickupPoint>();

            CmbPickupPoints.ItemsSource = points
                .Where(x => x.IsActive)
                .ToList();

            CmbPickupPoints.SelectedIndex =
                CmbPickupPoints.Items.Count > 0 ? 0 : -1;

            RefreshItems();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка загрузки корзины");
        }
    }

    private void RefreshItems()
    {
        DgCart.ItemsSource = null;
        DgCart.ItemsSource = _items;

        _totalSum = _items.Sum(x => x.LineTotal);
        TxtTotalSum.Text = $"Итого к оплате: {_totalSum:N2} руб.";
        UpdateDeliveryRules();
    }

    private void UpdateDeliveryRules()
    {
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

    private void DeliveryType_Changed(
        object sender,
        RoutedEventArgs e)
    {
        if (CmbPickupPoints == null || TxtAddress == null)
            return;

        var pickup = RbPickup.IsChecked == true;
        CmbPickupPoints.IsEnabled = pickup;
        TxtAddress.IsEnabled = !pickup;
    }

    private void DgCart_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (DgCart.SelectedItem is CartItem item)
            TxtQuantity.Text = item.Quantity.ToString();
    }

    private async void BtnApplyQuantity_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (DgCart.SelectedItem is not CartItem item)
        {
            MessageBox.Show("Выберите товар.");
            return;
        }

        if (!int.TryParse(TxtQuantity.Text, out var quantity) ||
            quantity <= 0)
        {
            MessageBox.Show("Введите целое положительное количество.");
            return;
        }

        if (item.Product == null ||
            quantity > item.Product.StockQuantity)
        {
            MessageBox.Show("Недостаточно товара на складе.");
            return;
        }

        try
        {
            if (_singleProduct != null)
            {
                item.Quantity = quantity;
                RefreshItems();
                return;
            }

            var response =
                await ApiClient.Instance.UpdateCartQuantityAsync(
                    item.Id,
                    quantity);

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show(
                    await response.Content.ReadAsStringAsync(),
                    "Ошибка");
                return;
            }

            await LoadDataAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private async void BtnRemove_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_singleProduct != null)
        {
            Close();
            return;
        }

        if (DgCart.SelectedItem is not CartItem item)
        {
            MessageBox.Show("Выберите товар.");
            return;
        }

        try
        {
            await ApiClient.Instance.RemoveFromCartAsync(item.Id);
            await LoadDataAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private async void BtnCheckout_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (_items.Count == 0)
        {
            MessageBox.Show("Корзина пуста.");
            return;
        }

        var pickup = RbPickup.IsChecked == true;
        string? address = null;
        int? pickupPointId = null;

        if (pickup)
        {
            if (CmbPickupPoints.SelectedItem is not PickupPoint point)
            {
                MessageBox.Show("Выберите ПВЗ.");
                return;
            }

            pickupPointId = point.Id;
        }
        else
        {
            address = TxtAddress.Text.Trim();

            if (string.IsNullOrWhiteSpace(address))
            {
                MessageBox.Show("Укажите адрес доставки.");
                return;
            }
        }

        var dto = new CreateOrderDto(
            pickup ? "PickupPoint" : "Courier",
            address,
            pickupPointId,
            _singleProduct?.Id,
            _singleProduct == null ? 1 : _items[0].Quantity);

        try
        {
            var response = await ApiClient.Instance.CreateOrderAsync(dto);

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show(
                    await response.Content.ReadAsStringAsync(),
                    "Ошибка оформления");
                return;
            }

            MessageBox.Show("Заказ успешно оформлен.");
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }
}