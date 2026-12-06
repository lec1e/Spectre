using Avalonia.Controls;
using Avalonia.Input;

namespace Froststrap.UI.Elements.Settings.Pages;

public partial class MarketplaceStudioPage : UserControl
{
    public MarketplaceStudioPage()
    {
        InitializeComponent();
    }

    private void SearchKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not ViewModels.Settings.MarketplaceStudioViewModel model)
            return;

        model.SearchCommand.Execute(null);
        e.Handled = true;
    }
}
