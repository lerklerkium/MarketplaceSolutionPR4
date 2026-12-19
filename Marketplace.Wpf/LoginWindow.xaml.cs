using System.Windows;

namespace Marketplace.Wpf;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
    }

    private async void BtnSubmit_Click(
        object sender,
        RoutedEventArgs e)
    {
        TxtError.Visibility = Visibility.Collapsed;

        if (string.IsNullOrWhiteSpace(TxtLogin.Text) ||
            string.IsNullOrWhiteSpace(TxtPassword.Password))
        {
            ShowError("Заполните логин и пароль.");
            return;
        }

        try
        {
            var auth = await ApiClient.Instance.LoginAsync(
                TxtLogin.Text.Trim(),
                TxtPassword.Password);

            if (auth == null)
            {
                ShowError("Неверный логин или пароль.");
                return;
            }

            ApiClient.Instance.SetAuth(auth);
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            ShowError("Не удалось подключиться к API. " + ex.Message);
        }
    }

    private void BtnRegister_Click(
        object sender,
        RoutedEventArgs e)
    {
        var window = new RegisterWindow { Owner = this };

        if (window.ShowDialog() == true)
        {
            TxtLogin.Text = window.RegisteredLogin;
            TxtPassword.Focus();
        }
    }

    private void ShowError(string message)
    {
        TxtError.Text = message;
        TxtError.Visibility = Visibility.Visible;
    }
}