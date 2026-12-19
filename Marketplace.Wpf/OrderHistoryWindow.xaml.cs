using System.Windows;
using System.Windows.Controls;
using Marketplace.Core;

namespace Marketplace.Wpf;

public partial class OrderHistoryWindow : Window
{
    private List<Order> _orders = new();

    public OrderHistoryWindow()
    {
        InitializeComponent();
        Loaded += OrderHistoryWindow_Loaded;
    }

    private async void OrderHistoryWindow_Loaded(
        object sender,
        RoutedEventArgs e)
    {
        try
        {
            _orders = await ApiClient.Instance.GetMyOrdersAsync()
                ?? new List<Order>();

            ApplySort();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка загрузки заказов");
        }
    }

    private void CmbSort_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
        => ApplySort();

    private void ApplySort()
    {
        if (LstOrders == null || CmbSort == null)
            return;

        LstOrders.ItemsSource = CmbSort.SelectedIndex == 0
            ? _orders.OrderByDescending(x => x.CreatedAt).ToList()
            : _orders.OrderBy(x => x.CreatedAt).ToList();
    }
}