using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using RickTokenRouter.Core;

namespace RickTokenRouter.Desktop;

public enum CloseChoice
{
    Cancel,
    Minimize,
    Exit
}

public sealed partial class CloseChoiceDialog : Window
{
    public AppLanguage Language { get; }

    public CloseChoiceDialog() : this(AppLanguage.Chinese)
    {
    }

    public CloseChoiceDialog(AppLanguage language)
    {
        Language = language;
        AvaloniaXamlLoader.Load(this);
        DataContext = this;
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(CloseChoice.Cancel);

    private void OnMinimize(object? sender, RoutedEventArgs e) => Close(CloseChoice.Minimize);

    private void OnExit(object? sender, RoutedEventArgs e) => Close(CloseChoice.Exit);
}
