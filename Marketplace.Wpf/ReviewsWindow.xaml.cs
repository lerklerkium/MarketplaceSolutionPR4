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

        PnlAddReview.Visibility =
            ApiClient.Instance.UserRole == "Guest"
                ? Visibility.Collapsed
                : Visibility.Visible;

        BtnDeleteReviewAdmin.Visibility =
            ApiClient.Instance.UserRole == "Admin"
                ? Visibility.Visible
                : Visibility.Collapsed;

        Loaded += ReviewsWindow_Loaded;
    }

    private async void ReviewsWindow_Loaded(
        object sender,
        RoutedEventArgs e)
        => await LoadReviewsAsync();

    private async Task LoadReviewsAsync()
    {
        try
        {
            LstReviews.ItemsSource =
                await ApiClient.Instance.GetReviewsAsync(_productId)
                ?? new List<Review>();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка загрузки отзывов");
        }
    }

    private async void BtnSubmitReview_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TxtReviewComment.Text))
        {
            MessageBox.Show("Введите текст отзыва.");
            return;
        }

        var rating = int.Parse(
            ((ComboBoxItem)CmbRating.SelectedItem).Content.ToString()!);

        try
        {
            var response = await ApiClient.Instance.AddReviewAsync(
                new CreateReviewDto(
                    _productId,
                    rating,
                    TxtReviewComment.Text));

            if (!response.IsSuccessStatusCode)
            {
                MessageBox.Show(
                    await response.Content.ReadAsStringAsync(),
                    "Ошибка");
                return;
            }

            TxtReviewComment.Clear();
            await LoadReviewsAsync();
            MessageBox.Show("Отзыв сохранён.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }

    private async void BtnDeleteReviewAdmin_Click(
        object sender,
        RoutedEventArgs e)
    {
        if (LstReviews.SelectedItem is not Review review)
        {
            MessageBox.Show("Выберите отзыв.");
            return;
        }

        if (MessageBox.Show(
                "Удалить выбранный отзыв?",
                "Подтверждение",
                MessageBoxButton.YesNo) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            if (await ApiClient.Instance.DeleteReviewAdminAsync(review.Id))
                await LoadReviewsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка");
        }
    }
}