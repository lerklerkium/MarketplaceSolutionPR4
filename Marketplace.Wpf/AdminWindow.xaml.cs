using System.Windows;
using System.Windows.Controls;
using Marketplace.Core;

namespace Marketplace.Wpf;

public partial class AdminWindow : Window
{
    public AdminWindow()
    {
        InitializeComponent();
        LoadOrders();
    }

    private async void LoadOrders()
    {
        var orders = await ApiClient.Instance.GetAllOrdersAdminAsync();
        DgAdminOrders.ItemsSource = orders;
    }

    private async void BtnChangeStatus_Click(object sender, RoutedEventArgs e)
    {
        if (DgAdminOrders.SelectedItem is not Order selectedOrder)
        {
            MessageBox.Show("Выберите заказ из таблицы!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string newStatus = ((ComboBoxItem)CmbStatuses.SelectedItem).Content.ToString()!;
        bool success = await ApiClient.Instance.UpdateOrderStatusAdminAsync(selectedOrder.Id, newStatus);
        if (success)
        {
            MessageBox.Show($"Статус заказа #{selectedOrder.Id} изменен на '{newStatus}'", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
            LoadOrders();
        }
    }

    private async void BtnCreateProduct_Click(object sender, RoutedEventArgs e)
    {
        if (!decimal.TryParse(TxtProductPrice.Text, out decimal price) ||
            !int.TryParse(TxtProductStock.Text, out int stock) ||
            !int.TryParse(TxtCategoryId.Text, out int catId))
        {
            MessageBox.Show("Заполните корректно числовые поля!", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dto = new CreateProductDto(TxtProductName.Text, TxtProductDesc.Text, price, stock, "1 шт", catId);
        bool success = await ApiClient.Instance.CreateProductAdminAsync(dto);
        if (success)
        {
            MessageBox.Show("Товар успешно создан!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
            TxtProductName.Clear();
            TxtProductDesc.Clear();
            TxtProductPrice.Clear();
        }
    }
}
