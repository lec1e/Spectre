using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Froststrap.Enums;
using Froststrap.Integrations;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Froststrap.UI.ViewModels.Settings;

public sealed class MarketplaceCategoryRow : NotifyPropertyChangedViewModel
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public bool IsHeader { get; init; }

    private bool _selected;
    public bool IsSelected { get => _selected; set => SetProperty(ref _selected, value); }
}

public sealed class MarketplaceSort
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public override string ToString() => Label;
}

public sealed class MarketplaceItemRow : NotifyPropertyChangedViewModel
{
    public required long Id { get; init; }
    public required string Name { get; init; }
    public required string TypeName { get; init; }
    public required string Creator { get; init; }
    public required string Description { get; init; }
    public required string PriceText { get; init; }
    public bool ForSale { get; init; }
    public long Price { get; init; }
    public bool IsBundle { get; init; }

    private Bitmap? _image;
    public Bitmap? Image { get => _image; set => SetProperty(ref _image, value); }
}

public sealed class MarketplaceStudioViewModel : NotifyPropertyChangedViewModel
{
    private readonly AccountStudioClient _client = new();
    private readonly List<MarketplaceItemRow> _items = [];
    private string? _cursor;
    private string _categoryId = "all";
    private string _keyword = "";
    private string _status = "Loading the Marketplace…";
    private bool _loading;
    private int _ticket;
    private MarketplaceItemRow? _selected;
    private MarketplaceSort _sort;

    public ObservableCollection<MarketplaceCategoryRow> Categories { get; } = [];
    public ObservableCollection<MarketplaceSort> Sorts { get; } =
    [
        new() { Id = "relevance", Label = "Relevance" },
        new() { Id = "favorites", Label = "Most favorited" },
        new() { Id = "bestselling", Label = "Bestselling" },
        new() { Id = "recent", Label = "Recently published" },
        new() { Id = "highest", Label = "Highest price" },
        new() { Id = "lowest", Label = "Lowest price" }
    ];
    public ObservableCollection<MarketplaceItemRow> Items { get; } = [];
    public ICommand SelectCategoryCommand { get; }
    public ICommand SearchCommand { get; }
    public ICommand LoadMoreCommand { get; }
    public ICommand SelectItemCommand { get; }
    public ICommand BuyCommand { get; }

    public MarketplaceStudioViewModel()
    {
        _sort = Sorts[0];
        string? group = null;
        foreach (var category in AccountStudioClient.MarketplaceCategories)
        {
            if (category.Group is not null && category.Group != group)
            {
                Categories.Add(new MarketplaceCategoryRow { Id = "header-" + category.Group, Label = category.Group.ToUpperInvariant(), IsHeader = true });
                group = category.Group;
            }

            Categories.Add(new MarketplaceCategoryRow { Id = category.Id, Label = category.Label, IsSelected = category.Id == "all" });
        }

        SelectCategoryCommand = new AsyncRelayCommand<string>(async id =>
        {
            if (string.IsNullOrEmpty(id) || id.StartsWith("header-", StringComparison.Ordinal) || id == _categoryId)
                return;
            _categoryId = id;
            foreach (var category in Categories)
                category.IsSelected = category.Id == id;
            await LoadAsync(false);
        });
        SearchCommand = new AsyncRelayCommand(() => LoadAsync(false));
        LoadMoreCommand = new AsyncRelayCommand(() => LoadAsync(true));
        SelectItemCommand = new RelayCommand<long>(Select);
        BuyCommand = new AsyncRelayCommand(BuyAsync);
        AccountVault.Changed += () => Dispatcher.UIThread.Post(() => _ = LoadAsync(false));
        _ = LoadAsync(false);
    }

    public string Keyword
    {
        get => _keyword;
        set => SetProperty(ref _keyword, value);
    }

    public MarketplaceSort Sort
    {
        get => _sort;
        set
        {
            if (SetProperty(ref _sort, value) && value is not null)
                _ = LoadAsync(false);
        }
    }

    public string Status { get => _status; set => SetProperty(ref _status, value); }
    public bool IsLoading { get => _loading; set => SetProperty(ref _loading, value); }
    public bool HasMore => !string.IsNullOrEmpty(_cursor);
    public string CountText => $"{Items.Count}{(HasMore ? "+" : "")} {(Items.Count == 1 && !HasMore ? "item" : "items")}";
    public MarketplaceItemRow? Selected
    {
        get => _selected;
        private set
        {
            if (SetProperty(ref _selected, value))
            {
                OnPropertyChanged(nameof(HasItem));
                OnPropertyChanged(nameof(CanBuy));
                OnPropertyChanged(nameof(PurchaseHint));
                OnPropertyChanged(nameof(ShowPurchaseHint));
            }
        }
    }

    public bool HasItem => Selected is not null;
    public bool CanBuy => Selected is { ForSale: true, IsBundle: false };
    public string PurchaseHint => Selected is { IsBundle: true } ? "Buy this bundle on the Roblox website." : "";
    public bool ShowPurchaseHint => PurchaseHint.Length > 0;
    public string PreviewTitle => Selected?.Name ?? "Select an item";
    public string PreviewMeta => Selected is null ? "" : $"{Selected.TypeName}    {Selected.PriceText}";
    public string PreviewCreator => Selected is null || string.IsNullOrWhiteSpace(Selected.Creator) ? "" : Selected.Creator;
    public string PreviewDescription => Selected?.Description ?? "";
    public Bitmap? PreviewImage => Selected?.Image;

    private void Select(long id)
    {
        Selected = Items.FirstOrDefault(item => item.Id == id);
        OnPropertyChanged(nameof(PreviewTitle));
        OnPropertyChanged(nameof(PreviewMeta));
        OnPropertyChanged(nameof(PreviewCreator));
        OnPropertyChanged(nameof(PreviewDescription));
        OnPropertyChanged(nameof(PreviewImage));
    }

    private async Task LoadAsync(bool append)
    {
        var ticket = ++_ticket;
        if (!append)
        {
            _cursor = null;
            _items.Clear();
            Items.Clear();
            Selected = null;
            OnPropertyChanged(nameof(PreviewTitle));
            OnPropertyChanged(nameof(PreviewMeta));
            OnPropertyChanged(nameof(PreviewCreator));
            OnPropertyChanged(nameof(PreviewDescription));
            OnPropertyChanged(nameof(PreviewImage));
        }

        IsLoading = true;
        Status = append ? "Loading more…" : "Searching the Marketplace…";
        try
        {
            var page = await _client.SearchCatalogAsync(_categoryId, Keyword, Sort?.Id ?? "relevance", append ? _cursor : null, CancellationToken.None);
            if (ticket != _ticket)
                return;

            var rows = page.Items.Select(item => new MarketplaceItemRow
            {
                Id = item.Id,
                Name = item.Name,
                TypeName = item.TypeName,
                Creator = item.Creator,
                Description = item.Description,
                PriceText = item.PriceText,
                ForSale = item.ForSale,
                Price = item.Price,
                IsBundle = item.IsBundle
            }).ToList();
            _items.AddRange(rows);
            foreach (var row in rows)
                Items.Add(row);
            _cursor = page.NextCursor;
            OnPropertyChanged(nameof(HasMore));
            OnPropertyChanged(nameof(CountText));
            Status = "";
            _ = LoadImagesAsync(rows, ticket);
        }
        catch (Exception ex)
        {
            if (ticket != _ticket)
                return;
            Status = ex is RobloxApiException or HttpRequestException ? ex.Message : "The Marketplace could not be loaded.";
        }
        finally
        {
            if (ticket == _ticket)
                IsLoading = false;
        }
    }

    private async Task LoadImagesAsync(List<MarketplaceItemRow> rows, int ticket)
    {
        try
        {
            await LoadBatchAsync(rows.Where(row => !row.IsBundle).ToList(), ThumbnailType.Asset, ticket);
            await LoadBatchAsync(rows.Where(row => row.IsBundle).ToList(), ThumbnailType.BundleThumbnail, ticket);
        }
        catch (Exception ex)
        {
            App.Logger.WriteException("Marketplace", ex);
        }
    }

    private async Task LoadBatchAsync(List<MarketplaceItemRow> rows, ThumbnailType type, int ticket)
    {
        if (rows.Count == 0 || ticket != _ticket)
            return;

        var thumbs = new Dictionary<long, string>();
        var ids = rows.Select(row => row.Id).ToList();
        for (var index = 0; index < ids.Count; index += 100)
        {
            var batch = await _client.GetThumbnailsAsync(ids.Skip(index).Take(100).ToList(), type, "150x150", CancellationToken.None);
            foreach (var pair in batch)
                thumbs[pair.Key] = pair.Value;
        }

        foreach (var row in rows)
        {
            if (ticket != _ticket)
                return;
            if (!thumbs.TryGetValue(row.Id, out var url))
                continue;
            row.Image = await AccountImages.LoadAsync(_client, url);
            if (Selected?.Id == row.Id)
                OnPropertyChanged(nameof(PreviewImage));
        }
    }

    private async Task BuyAsync()
    {
        var item = Selected;
        if (item is null || !item.ForSale || item.IsBundle)
            return;

        var price = item.Price == 0 ? "free" : $"R$ {item.Price}";
        var confirm = await Frontend.ShowMessageBox(
            $"Buy {item.Name} for {price} with this Roblox account?",
            MessageBoxImage.Question,
            MessageBoxButton.YesNo,
            MessageBoxResult.No);
        if (confirm != MessageBoxResult.Yes)
            return;

        try
        {
            Status = $"Buying {item.Name}…";
            await _client.BuyAssetAsync(item.Id, item.Price, CancellationToken.None);
            Status = $"Bought {item.Name}.";
        }
        catch (Exception ex) when (ex is RobloxApiException or HttpRequestException or JsonException)
        {
            Status = string.IsNullOrWhiteSpace(ex.Message) ? "Roblox did not complete that purchase." : ex.Message;
        }
    }
}
