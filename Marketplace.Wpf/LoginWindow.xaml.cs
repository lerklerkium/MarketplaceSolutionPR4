using System.Windows;

namespace Marketplace.Wpf;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
    }

    private async void BtnSubmit_Click(object sender, RoutedEventArgs e)
    {
        TxtError.Visibility = Visibility.Collapsed;

        if (string.IsNullOrWhiteSpace(TxtLogin.Text) || string.IsNullOrWhiteSpace(TxtPassword.Password))
        {
            TxtError.Text = "Заполните все поля!";
            TxtError.Visibility = Visibility.Visible;
            return;
        }

        var authResult = await ApiClient.Instance.LoginAsync(TxtLogin.Text, TxtPassword.Password);

        if (authResult != null)
        {
            ApiClient.Instance.SetAuth(authResult);
            DialogResult = true;
            Close();
        }
        else
        {
            TxtError.Text = "Неверный логин или пароль!";
            TxtError.Visibility = Visibility.Visible;
        }
    }
}