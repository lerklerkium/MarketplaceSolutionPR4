using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Marketplace.Core;

namespace Marketplace.Wpf;

public partial class AdminWindow : Window
{
    private int _editingProductId;
    private List<Category> _categories = new();

    public AdminWindow()
    {
        InitializeComponent();
        CmbStatuses.ItemsSource = OrderStatuses.All;
        CmbStatuses.SelectedIndex = 0;
        Loaded += AdminWindow_Loaded;
    }

    private async void AdminWindow_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        await LoadAllAsync();
    }

    private async Task LoadAllAsync()
    {
        try
        {
            _categories = await ApiClient.Instance.GetCategoriesAsync()
                ?? new List<Category>();

            CmbProductCategory.ItemsSource = _categories;
            DgCategories.ItemsSource = _categories;

            await LoadProductsAsync();
            await LoadPickupPointsAsync();
            await LoadOrdersAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка загрузки данных");
        }
    }

    private async Task LoadProductsAsync()
    {
        DgProducts.ItemsSource =
            await ApiClient.Instance.GetProductsAsync()
            ?? new List<Product>();
    }

    private async Task LoadPickupPointsAsync()
    {
        DgPickupPoints.ItemsSource =
            await ApiClient.Instance.GetPickupPointsAsync()
            ?? new List<PickupPoint>();
    }

    private async Task LoadOrdersAsync()
    {
        DgAdminOrders.ItemsSource =
            await ApiClient.Instance.GetAllOrdersAdminAsync()
            ?? new List<Order>();
    }

    private void DgProducts_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (DgProducts.SelectedItem is not Product product)
            return;

        _editingProductId = product.Id;
        TxtProductName.Text = product.Name;
        TxtProductDescription.Text = product.Description;
        TxtProductPrice.Text = product.Price.ToString(
            CultureInfo.CurrentCulture);
        TxtProductStock.Text = product.StockQuantity.ToString();
        TxtUnitsPerPackage.Text = product.UnitsPerPackage;
        TxtImagePath.Text = product.ImagePath;
        ChkProductAvailable.IsChecked = product.IsAvailable;
        CmbProductCategory.SelectedValue = product.CategoryId;
    }

    private void BtnNewProduct_Click(
        object sender,
        RoutedEventArgs e)
    {
        _editingProductId = 0;
        DgProducts.SelectedItem = null;
        TxtProductName.Clear();
        TxtProductDescription.Clear();
        TxtProductPrice.Clear();
        TxtProductStock.Text = "0";
        TxtUnitsPerPackage.Text = "1 шт.";
        TxtImagePath.Text = "placeholder.png";
        ChkProductAvailable.IsChecked = true;

        if (_categories.Count > 0)
            CmbProductCategory.SelectedIndex = 0;
    }

    private async void BtnSaveProduct_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (!TryReadPrice(TxtProductPrice.Text, out var price) ||
            price < 0)
        {
            MessageBox.Show("Введите корректную цену.");
            return;
        }

        if (!int.TryParse(TxtProductStock.Text, out var stock) ||
            stock < 0)
        {
            MessageBox.Show("Введите корректный остаток.");
            return;
        }

        if (CmbProductCategory.SelectedItem is not Category category)
        {
            MessageBox.Show("Выберите категорию.");
            return;
        }

        if (string.IsNullOrWhiteSpace(TxtProductName.Text))
        {
            MessageBox.Show("Введите название товара.");
            return;
        }

        var dto = new ProductWriteDto(
            TxtProductName.Text.Trim(),
            TxtProductDescription.Text.Trim(),
            price,
            stock,
            TxtUnitsPerPackage.Text.Trim(),
            TxtImagePath.Text.Trim(),
            ChkProductAvailable.IsChecked == true,
            category.Id);

        try
        {
            var response = _editingProductId == 0
                ? await ApiClient.Instance.CreateProductAdminAsync(dto)
                : await ApiClient.Instance.UpdateProductAdminAsync(
                    _editingProductId,
                    dto);

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show(
                    await response.Content.ReadAsStringAsync(),
                    "Ошибка сохранения");
                return;
            }

            MessageBox.Show("Товар сохранён.");
            BtnNewProduct_Click(sender, e);
            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private void DgCategories_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (DgCategories.SelectedItem is Category category)
            TxtCategoryName.Text = category.Name;
    }

    private async void BtnAddCategory_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtCategoryName.Text))
        {
            MessageBox.Show("Введите название категории.");
            return;
        }

        try
        {
            if (!await ApiClient.Instance.CreateCategoryAdminAsync(
                    TxtCategoryName.Text.Trim()))
            {
                MessageBox.Show("Не удалось добавить категорию.");
                return;
            }

            TxtCategoryName.Clear();
            await LoadAllAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private async void BtnUpdateCategory_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (DgCategories.SelectedItem is not Category category)
        {
            MessageBox.Show("Выберите категорию.");
            return;
        }

        try
        {
            if (!await ApiClient.Instance.UpdateCategoryAdminAsync(
                    category.Id,
                    TxtCategoryName.Text.Trim()))
            {
                MessageBox.Show("Не удалось изменить категорию.");
                return;
            }

            await LoadAllAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private void DgPickupPoints_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (DgPickupPoints.SelectedItem is not PickupPoint point)
            return;

        TxtPickupName.Text = point.Name;
        TxtPickupAddress.Text = point.Address;
        ChkPickupActive.IsChecked = point.IsActive;
    }

    private PickupPointWriteDto? ReadPickupPoint()
    {
        if (string.IsNullOrWhiteSpace(TxtPickupName.Text) ||
            string.IsNullOrWhiteSpace(TxtPickupAddress.Text))
        {
            MessageBox.Show("Заполните название и адрес ПВЗ.");
            return null;
        }

        return new PickupPointWriteDto(
            TxtPickupName.Text.Trim(),
            TxtPickupAddress.Text.Trim(),
            ChkPickupActive.IsChecked == true);
    }

    private async void BtnAddPickupPoint_Click(
        object sender,
        RoutedEventArgs e)
    {
        var dto = ReadPickupPoint();
        if (dto == null)
            return;

        try
        {
            if (await ApiClient.Instance.CreatePickupPointAdminAsync(dto))
            {
                TxtPickupName.Clear();
                TxtPickupAddress.Clear();
                await LoadPickupPointsAsync();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private async void BtnUpdatePickupPoint_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (DgPickupPoints.SelectedItem is not PickupPoint point)
        {
            MessageBox.Show("Выберите ПВЗ.");
            return;
        }

        var dto = ReadPickupPoint();
        if (dto == null)
            return;

        try
        {
            if (await ApiClient.Instance.UpdatePickupPointAdminAsync(
                    point.Id,
                    dto))
            {
                await LoadPickupPointsAsync();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private async void BtnChangeStatus_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (DgAdminOrders.SelectedItem is not Order order)
        {
            MessageBox.Show("Выберите заказ.");
            return;
        }

        if (CmbStatuses.SelectedItem is not string status)
            return;

        try
        {
            if (await ApiClient.Instance.UpdateOrderStatusAdminAsync(
                    order.Id,
                    status))
            {
                await LoadOrdersAsync();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private static bool TryReadPrice(
        string text,
        out decimal price)
    {
        return decimal.TryParse(
                   text,
                   NumberStyles.Number,
                   CultureInfo.CurrentCulture,
                   out price) ||
               decimal.TryParse(
                   text,
                   NumberStyles.Number,
                   CultureInfo.InvariantCulture,
                   out price);
    }
}