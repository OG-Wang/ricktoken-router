using System.Globalization;
using Avalonia.Data.Converters;
using RickTokenRouter.Core;

namespace RickTokenRouter.Desktop;

public sealed class LanguageTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var language = value is AppLanguage appLanguage ? appLanguage : AppLanguage.Chinese;
        return Localization.Get(parameter?.ToString() ?? string.Empty, language);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
