using System.Windows;
using System.Windows.Controls;
using Marketplace.Core;

namespace Marketplace.Wpf;

public partial class ReviewsWindow : Window
{
    private readonly int _productId;

    public ReviewsWindow(int productId, string productName)
    {
        InitializeComponent();
        _productId = productId;
        TxtTitle.Text = $"Отзывы: {productName}";

        PnlAddReview.Visibility = ApiClient.Instance.UserRole == "Guest"
            ? Visibility.Collapsed
            : Visibility.Visible;

        LoadReviews();
    }

    private async void LoadReviews()
    {
        var reviews = await ApiClient.Instance.GetReviewsAsync(_productId);
        LstReviews.ItemsSource = reviews;
    }

    private async void BtnSubmitReview_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtReviewComment.Text))
        {
            MessageBox.Show("Введите текст отзыва!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int rating = int.Parse(((ComboBoxItem)CmbRating.SelectedItem).Content.ToString()!);
        var dto = new CreateReviewDto(_productId, rating, TxtReviewComment.Text);

        bool success = await ApiClient.Instance.AddReviewAsync(dto);
        if (success)
        {
            MessageBox.Show("Спасибо за отзыв!", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
            TxtReviewComment.Clear();
            LoadReviews();
        }
    }
}