using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace Marketplace.Wpf.Converters;

public class ProductImageConverter : IValueConverter
{
    public object? Convert(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture)
    {
        var fileName = Path.GetFileName(value?.ToString());

        if (string.IsNullOrWhiteSpace(fileName))
            fileName = "placeholder.png";

        var path = Path.Combine(
            AppContext.BaseDirectory,
            "Assets",
            "Images",
            fileName);

        if (!File.Exists(path) && fileName != "placeholder.png")
        {
            path = Path.Combine(
                AppContext.BaseDirectory,
                "Assets",
                "Images",
                "placeholder.png");
        }

        if (!File.Exists(path))
            return null;

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 180;
            image.UriSource = new Uri(path, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture)
        => throw new NotSupportedException();
}