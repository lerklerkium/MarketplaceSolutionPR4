using System.Windows;
using Marketplace.Core;

namespace Marketplace.Wpf;

public partial class RegisterWindow : Window
{
    public string RegisteredLogin { get; private set; } = string.Empty;

    public RegisterWindow()
    {
        InitializeComponent();
    }

    private async void BtnRegister_Click(
        object sender,
        RoutedEventArgs e)
    {
        var login = TxtLogin.Text.Trim();

        if (login.Length < 3)
        {
            MessageBox.Show(
                "Логин должен содержать не менее 3 символов.",
                "Проверка данных",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (TxtPassword.Password.Length < 6)
        {
            MessageBox.Show(
                "Пароль должен содержать не менее 6 символов.",
                "Проверка данных",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (TxtPassword.Password != TxtConfirmPassword.Password)
        {
            MessageBox.Show(
                "Пароли не совпадают.",
                "Проверка данных",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        try
        {
            var response = await ApiClient.Instance.RegisterAsync(
                new RegisterDto(
                    login,
                    TxtPassword.Password,
                    TxtConfirmPassword.Password));

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();

                MessageBox.Show(
                    error,
                    "Ошибка регистрации",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            RegisteredLogin = login;

            MessageBox.Show(
                "Регистрация выполнена успешно.",
                "Регистрация",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Не удалось подключиться к API.\n" + ex.Message,
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}