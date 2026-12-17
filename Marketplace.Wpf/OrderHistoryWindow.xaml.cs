using System.Windows;
using System.Windows.Controls;
using Marketplace.Core;

namespace Marketplace.Wpf;

public partial class OrderHistoryWindow : Window
{
    private List<Order> _allOrders = new();

    public OrderHistoryWindow()
    {
        InitializeComponent();
        LoadOrders();
    }

    private async void LoadOrders()
    {
        _allOrders = await ApiClient.Instance.GetMyOrdersAsync() ?? new List<Order>();
        ApplySort();
    }

    private void CmbSort_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplySort();
    }

    private void ApplySort()
    {
        if (LstOrders == null || CmbSort == null || _allOrders == null)
            return;

        bool isNewest = CmbSort.SelectedIndex == 0;
        LstOrders.ItemsSource = isNewest
            ? _allOrders.OrderByDescending(o => o.CreatedAt).ToList()
            : _allOrders.OrderBy(o => o.CreatedAt).ToList();
    }
}