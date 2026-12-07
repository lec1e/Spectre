using Avalonia.Controls;
using Avalonia.Input;
using Froststrap.UI.ViewModels.Settings;

namespace Froststrap.UI.Elements.Settings.Pages;

public partial class MarketplaceStudioPage : UserControl
{
    private MarketplaceStudioViewModel? _model;

    public MarketplaceStudioPage()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook(DataContext as MarketplaceStudioViewModel);
        Stage.StatusChanged += OnStageStatus;
    }

    private void Hook(MarketplaceStudioViewModel? model)
    {
        if (_model is not null)
            _model.LiveChanged -= OnLive;

        _model = model;
        if (_model is null)
            return;

        _model.LiveChanged += OnLive;
        if (_model.LiveDocument is not null)
            _ = Stage.ApplyAsync(_model.LiveDocument);
    }

    private void OnLive(object? sender, EventArgs e)
    {
        if (_model?.LiveDocument is string document)
            _ = Stage.ApplyAsync(document);
    }

    private void OnStageStatus(string state, string? message, long? assetId)
    {
        if (_model is null)
            return;

        if (state == "shown")
        {
            _model.NotePreviewShown(assetId);
            return;
        }

        if (state is not ("failed" or "loading"))
            return;

        _model.Status = state == "failed"
            ? message ?? "That preview could not be opened."
            : "Opening the preview…";
        if (state == "failed")
            _model.UseLiveModelFallback(assetId);
    }

    private void SearchKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MarketplaceStudioViewModel model)
            return;

        model.SearchCommand.Execute(null);
        e.Handled = true;
    }
}
