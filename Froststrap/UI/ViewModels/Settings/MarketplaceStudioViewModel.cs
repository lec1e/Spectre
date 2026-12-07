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
    public long ProductId { get; init; }
    public long SellerId { get; init; }
    public string PreviewMode { get; init; } = "photo";
    public string AssetType { get; init; } = "";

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
    private bool _showLive;
    private int _previewStep;
    private int _previewTicket;
    private AvatarSnapshot? _avatar;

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
    public ICommand DownloadCommand { get; }
    public ICommand DownloadModelCommand { get; }
    public event EventHandler? LiveChanged;
    public string? LiveDocument { get; private set; }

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
        DownloadCommand = new AsyncRelayCommand(DownloadAsync);
        DownloadModelCommand = new AsyncRelayCommand(DownloadModelAsync);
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
                OnPropertyChanged(nameof(CanDownload));
                OnPropertyChanged(nameof(CanDownload3D));
            }
        }
    }

    public bool HasItem => Selected is not null;
    public bool CanBuy => Selected is { ForSale: true };
    public bool CanDownload => Selected is { IsBundle: false };
    public bool CanDownload3D => Selected is { IsBundle: false } && Selected.PreviewMode is "item" or "outfit";
    public bool ShowLive
    {
        get => _showLive;
        private set
        {
            if (SetProperty(ref _showLive, value))
                OnPropertyChanged(nameof(ShowPhoto));
        }
    }

    public bool ShowPhoto => !ShowLive;
    public string PurchaseHint => Selected is { ForSale: false } ? "This item is off sale." : "";
    public bool ShowPurchaseHint => PurchaseHint.Length > 0;
    public string PreviewTitle => Selected?.Name ?? "Select an item";
    public string PreviewMeta => Selected is null ? "" : $"{Selected.TypeName}    {Selected.PriceText}";
    public string PreviewCreator => Selected is null || string.IsNullOrWhiteSpace(Selected.Creator) ? "" : Selected.Creator;
    public string PreviewDescription => Selected?.Description ?? "";
    public Bitmap? PreviewImage => Selected?.Image;

    private void Select(long id)
    {
        var row = Items.FirstOrDefault(item => item.Id == id);
        Selected = row;
        _previewStep = 0;
        ShowLive = false;
        OnPropertyChanged(nameof(PreviewTitle));
        OnPropertyChanged(nameof(PreviewMeta));
        OnPropertyChanged(nameof(PreviewCreator));
        OnPropertyChanged(nameof(PreviewDescription));
        OnPropertyChanged(nameof(PreviewImage));
        if (row is not null)
            _ = ShowPreviewAsync(row, ++_previewTicket);
    }

    public void NotePreviewShown(long? assetId)
    {
        if (_previewStep != 1 || (assetId is > 0 && Selected?.Id != assetId))
            return;

        _previewStep = 2;
        if (Status.StartsWith("Opening", StringComparison.Ordinal) || Status == "Drag the model to turn it.")
            Status = "";
    }

    public void UseLiveModelFallback(long? assetId)
    {
        if (Selected is null || !CanDownload3D || _previewStep != 1)
            return;
        if (assetId is > 0 && assetId != Selected.Id)
            return;
        if (Selected.AssetType is "Head" or "DynamicHead")
        {
            _previewStep = 2;
            ShowLive = false;
            Status = "This head has no 3D preview.";
            return;
        }

        _previewStep = 2;
        _ = ShowTexturedFallbackAsync(Selected);
    }

    private async Task ShowPreviewAsync(MarketplaceItemRow row, int ticket)
    {
        try
        {
            if (row.PreviewMode is "bundle" or "motion" && row.IsBundle)
            {
                Status = $"Opening {row.Name}…";
                var pieces = await _client.GetBundlePiecesAsync(row.Id, CancellationToken.None);
                if (ticket != _previewTicket || Selected?.Id != row.Id)
                    return;
                var wearable = pieces.Where(piece => piece.TypeName != "Model").ToArray();
                var chosen = wearable.Length > 0 ? wearable : pieces.ToArray();
                if (chosen.Length == 0)
                {
                    Status = "This bundle has no 3D preview.";
                    return;
                }

                if (row.PreviewMode == "motion" || chosen.All(IsMotion))
                {
                    var clip = chosen.FirstOrDefault(IsMotion);
                    if (clip is null)
                    {
                        Status = "This bundle has no 3D preview.";
                        return;
                    }
                    await PublishOnAvatarAsync(row.Id, MotionToken(clip.TypeName, clip.Id), true, 0, ticket);
                    return;
                }

                if (row.AssetType == "Head")
                {
                    var head = chosen.FirstOrDefault(piece => piece.TypeName is "DynamicHead" or "Head");
                    if (head is null)
                    {
                        Status = "This head has no 3D preview.";
                        return;
                    }
                    PublishLoosePiece(row.Id, head.Id, head.TypeName);
                    return;
                }

                if (chosen.All(IsLayered))
                {
                    PublishPieces(row.Id, chosen);
                    return;
                }

                PublishOutfit(row.Id, chosen.Select(piece => (piece.Id, piece.Name, piece.TypeName)).ToArray(), "idle:0", false, 0);
                return;
            }

            if (row.PreviewMode == "photo")
                return;

            if (ticket != _previewTicket)
                return;

            Status = $"Opening {row.Name}…";
            if (row.PreviewMode == "motion")
            {
                await PublishOnAvatarAsync(row.Id, MotionToken(row.AssetType, row.Id), true, 0, ticket);
                return;
            }

            if (row.PreviewMode == "background")
            {
                await PublishOnAvatarAsync(row.Id, "idle:0", false, row.Id, ticket);
                return;
            }

            if (row.PreviewMode == "outfit")
            {
                PublishOutfit(row.Id, [(row.Id, row.Name, string.IsNullOrWhiteSpace(row.AssetType) ? "Shirt" : row.AssetType)], "idle:0", false, 0);
                return;
            }

            _previewStep = 1;
            ShowLive = true;
            LiveDocument = JsonSerializer.Serialize(new { kind = "item", assetId = row.Id, assetType = row.AssetType });
            LiveChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex) when (ex is RobloxApiException or HttpRequestException)
        {
            if (ticket == _previewTicket)
                Status = ex.Message;
        }
    }

    private async Task PublishOnAvatarAsync(long assetId, string animation, bool playing, long backgroundId, int ticket)
    {
        AvatarSnapshot? avatar = null;
        try
        {
            _avatar ??= await _client.GetAvatarAsync(CancellationToken.None);
            avatar = _avatar;
        }
        catch (Exception ex) when (ex is RobloxApiException or HttpRequestException)
        {
            avatar = null;
        }

        if (ticket != _previewTicket || Selected?.Id != assetId)
            return;

        var worn = AvatarPieces(avatar, animation);
        var background = backgroundId > 0
            ? backgroundId
            : avatar?.Assets.FirstOrDefault(asset => asset.TypeName == "AvatarBackground")?.Id ?? 0;
        PublishOutfit(assetId, worn, animation, playing, background, avatar);
    }

    private static List<(long Id, string Name, string TypeName)> AvatarPieces(AvatarSnapshot? avatar, string animation)
    {
        var worn = (avatar?.Assets ?? []).Where(asset => asset.TypeName != "AvatarBackground").Select(asset => (asset.Id, asset.Name, asset.TypeName)).ToList();
        if (!animation.StartsWith("mood.", StringComparison.Ordinal))
            return worn;

        var head = worn.FirstOrDefault(asset => asset.TypeName is "DynamicHead" or "Head");
        if (head.Id is 0 or 15093053680 or 134082579 || (head.Name?.Contains("headless", StringComparison.OrdinalIgnoreCase) ?? false))
        {
            worn = worn.Where(asset => asset.TypeName is not ("DynamicHead" or "Head")).ToList();
            worn.Add((10638267973, "Classic head", "DynamicHead"));
        }

        return worn;
    }

    private void PublishLoosePiece(long assetId, long pieceId, string assetType)
    {
        _previewStep = 1;
        ShowLive = true;
        LiveDocument = JsonSerializer.Serialize(new
        {
            kind = "item",
            assetId,
            assetIds = new[] { pieceId },
            assetType
        });
        LiveChanged?.Invoke(this, EventArgs.Empty);
    }

    private void PublishPieces(long assetId, IReadOnlyList<BundlePiece> pieces)
    {
        _previewStep = 1;
        ShowLive = true;
        LiveDocument = JsonSerializer.Serialize(new
        {
            kind = pieces.Count == 1 ? "item" : "items",
            assetId,
            assetIds = pieces.Select(piece => piece.Id).ToArray()
        });
        LiveChanged?.Invoke(this, EventArgs.Empty);
    }

    private void PublishOutfit(long assetId, IReadOnlyList<(long Id, string Name, string TypeName)> pieces, string animation, bool playing, long backgroundId, AvatarSnapshot? avatar = null)
    {
        _previewStep = 1;
        ShowLive = true;
        var paint = avatar?.Paint ?? new BodyPaint("A3A2A5", "A3A2A5", "A3A2A5", "A3A2A5", "A3A2A5", "A3A2A5", 1, 1, 1, 0, 0);
        var rig = avatar?.RigType;
        if (string.IsNullOrWhiteSpace(rig))
            rig = "R15";
        LiveDocument = JsonSerializer.Serialize(new
        {
            kind = "outfit",
            assetId,
            animation,
            speed = 1,
            playing,
            backgroundId,
            outfit = new
            {
                playerAvatarType = rig,
                scale = new
                {
                    height = paint.Height,
                    width = paint.Width,
                    head = paint.HeadScale,
                    depth = paint.Width,
                    proportion = paint.Proportion,
                    bodyType = paint.BodyType
                },
                bodyColor3s = new
                {
                    headColor3 = Hash(paint.Head),
                    torsoColor3 = Hash(paint.Torso),
                    leftArmColor3 = Hash(paint.LeftArm),
                    rightArmColor3 = Hash(paint.RightArm),
                    leftLegColor3 = Hash(paint.LeftLeg),
                    rightLegColor3 = Hash(paint.RightLeg)
                },
                assets = pieces.Select(piece => new
                {
                    id = piece.Id,
                    name = piece.Name,
                    assetType = new { name = piece.TypeName }
                })
            }
        });
        LiveChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string Hash(string color)
    {
        var text = (color ?? "").Trim();
        if (text.Length == 0)
            return "#A3A2A5";
        return text.StartsWith('#') ? text : "#" + text;
    }

    private static string MotionToken(string typeName, long id)
    {
        var text = id.ToString(CultureInfo.InvariantCulture);
        return typeName switch
        {
            "MoodAnimation" => "mood." + text,
            "WalkAnimation" => "set.walk." + text,
            "RunAnimation" => "set.run." + text,
            "JumpAnimation" => "set.jump." + text,
            "FallAnimation" => "set.fall." + text,
            "ClimbAnimation" => "set.climb." + text,
            "SwimAnimation" => "set.swim." + text,
            "IdleAnimation" => "set.idle." + text,
            _ => "emote." + text
        };
    }

    private static bool IsMotion(BundlePiece piece) => piece.TypeName is "EmoteAnimation" or "MoodAnimation" or "WalkAnimation" or "RunAnimation" or "JumpAnimation" or "FallAnimation" or "ClimbAnimation" or "SwimAnimation" or "IdleAnimation" or "DeathAnimation" or "PoseAnimation" or "Animation";

    private static bool IsLayered(BundlePiece piece) => piece.TypeName is "TShirtAccessory" or "ShirtAccessory" or "PantsAccessory" or "JacketAccessory" or "SweaterAccessory" or "ShortsAccessory" or "LeftShoeAccessory" or "RightShoeAccessory" or "DressSkirtAccessory";

    private async Task ShowTexturedFallbackAsync(MarketplaceItemRow row)
    {
        try
        {
            Status = $"Opening {row.Name}…";
            var package = await _client.GetModelAsync(row.Id, avatar: false, CancellationToken.None);
            if (Selected?.Id != row.Id)
                return;
            var textures = new Dictionary<string, string>();
            foreach (var (name, png) in package.Surfaces)
            {
                if (png is not { Length: > 8 } || string.IsNullOrWhiteSpace(name))
                    continue;
                var mime = png[0] == 0xFF && png[1] == 0xD8 ? "image/jpeg" : "image/png";
                textures[name] = "data:" + mime + ";base64," + Convert.ToBase64String(png);
            }

            var shot = package.Shot;
            LiveDocument = JsonSerializer.Serialize(new
            {
                kind = "mesh",
                assetId = row.Id,
                objText = package.Obj,
                mtl = package.Material ?? "",
                textures,
                shot = shot is null ? null : new
                {
                    eye = new[] { shot.Value.EyeX, shot.Value.EyeY, shot.Value.EyeZ },
                    target = new[] { shot.Value.TargetX, shot.Value.TargetY, shot.Value.TargetZ }
                }
            });
            if (LiveDocument.Length > 6_000_000)
                throw new RobloxApiException("This model is too large to preview here.");
            ShowLive = true;
            LiveChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex) when (ex is RobloxApiException or HttpRequestException or InvalidOperationException)
        {
            if (Selected?.Id != row.Id)
                return;
            ShowLive = false;
            Status = "This item has no 3D preview.";
        }
    }

    private async Task DownloadAsync()
    {
        if (Selected is null || !CanDownload)
            return;

        try
        {
            Status = "Downloading the asset…";
            var file = await _client.DownloadAssetAsync(Selected.Id, Selected.Name, Selected.AssetType, CancellationToken.None);
            await AccountImages.SaveAsync(file);
            Status = $"Saved {file.FileName}";
        }
        catch (Exception ex) when (ex is RobloxApiException or HttpRequestException)
        {
            Status = ex.Message;
        }
    }

    private async Task DownloadModelAsync()
    {
        if (Selected is null || !CanDownload3D)
            return;

        try
        {
            Status = "Downloading the 3D model…";
            var package = await _client.GetModelAsync(Selected.Id, avatar: false, CancellationToken.None);
            await AccountImages.SaveManyAsync(AccountStudioClient.SafeFileName(Selected.Name, Selected.Id, "3d"), package.Files);
            Status = "Saved the mesh and texture.";
        }
        catch (Exception ex) when (ex is RobloxApiException or HttpRequestException or IOException or InvalidOperationException)
        {
            Status = ex.Message;
        }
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
            ShowLive = false;
            _previewStep = 0;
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
                IsBundle = item.IsBundle,
                ProductId = item.ProductId,
                SellerId = item.SellerId,
                PreviewMode = item.PreviewMode,
                AssetType = item.AssetType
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
        if (item is null || !item.ForSale)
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
            if (item.IsBundle)
                await _client.BuyBundleAsync(item.Id, item.Price, CancellationToken.None);
            else
                await _client.BuyAssetAsync(item.Id, item.Price, CancellationToken.None, item.ProductId, item.SellerId);
            Status = $"Bought {item.Name}.";
        }
        catch (Exception ex) when (ex is RobloxApiException or HttpRequestException or JsonException)
        {
            Status = string.IsNullOrWhiteSpace(ex.Message) ? "Roblox did not complete that purchase." : ex.Message;
        }
    }
}
