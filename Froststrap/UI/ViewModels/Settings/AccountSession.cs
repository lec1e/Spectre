using Froststrap.Integrations;
using Froststrap.UI.ViewModels;
using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;

namespace Froststrap.UI.ViewModels.Settings;

public sealed class AccountCard : NotifyPropertyChangedViewModel
{
    public required long UserId { get; init; }
    public required string DisplayName { get; init; }
    public required string Username { get; init; }
    public bool Saved { get; init; } = true;

    private bool _active;
    public bool IsActive
    {
        get => _active;
        set
        {
            if (SetProperty(ref _active, value))
                OnPropertyChanged(nameof(Line));
        }
    }

    public string Line
    {
        get
        {
            var line = string.IsNullOrWhiteSpace(Username) ? DisplayName : $"{DisplayName}   @{Username}";
            if (IsActive)
                line += "   now";
            if (!Saved)
                line += "   not saved";
            return line;
        }
    }
}

public sealed class AccountSession : NotifyPropertyChangedViewModel
{
    public static AccountSession Instance { get; } = new();

    private string _status = "Sign in to Roblox. The account shows up here, and Save login keeps it.";
    private string? _notice;
    private AccountCard? _selected;

    private AccountSession()
    {
        SelectCommand = new RelayCommand<long>(AccountVault.Select);
        RemoveCommand = new RelayCommand<long>(Remove);
        CaptureCommand = new AsyncRelayCommand(CaptureAsync);
        AccountVault.Changed += Reload;
        Reload();
        AccountVault.WatchRobloxLogins();
    }

    public ObservableCollection<AccountCard> Accounts { get; } = [];
    public ICommand SelectCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand CaptureCommand { get; }
    public string Status { get => _status; private set => SetProperty(ref _status, value); }

    public AccountCard? Selected
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value) || value is not { IsActive: false })
                return;

            AccountVault.Select(value.UserId);
        }
    }

    public static long UserId => AccountVault.Active()?.UserId ?? App.Cookies.User?.Id ?? 0;

    public static string DisplayName => AccountVault.Active()?.Label ?? App.Cookies.User?.DisplayName ?? "";

    public static string Username => AccountVault.Active()?.Username ?? App.Cookies.User?.Username ?? "";

    public static string Cookie
    {
        get
        {
            var saved = AccountVault.Active()?.Cookie;
            if (!string.IsNullOrWhiteSpace(saved))
                return saved;
            return App.Cookies.GetAuthCookie();
        }
    }

    private void Reload()
    {
        var selected = AccountVault.ActiveUserId;
        var cards = AccountVault.Accounts.Select(account => new AccountCard
        {
            UserId = account.UserId,
            DisplayName = account.Label,
            Username = account.Username,
            Saved = account.Saved,
            IsActive = account.UserId == selected
        }).ToList();

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            Accounts.Clear();
            foreach (var card in cards)
                Accounts.Add(card);
            Selected = Accounts.FirstOrDefault(card => card.IsActive);
            var active = Selected;
            Status = _notice ?? (active is null
                ? "Sign in to Roblox. The account shows up here, and Save login keeps it."
                : active.Saved ? $"Using {active.DisplayName}." : $"{active.DisplayName} is signed in. Save login to keep it.");
            _notice = null;
        });
    }

    private void Remove(long userId)
    {
        var card = Accounts.FirstOrDefault(item => item.UserId == userId);
        var removed = AccountVault.IsSaved(userId) ? AccountVault.Forget(userId) : AccountVault.Dismiss(userId);
        if (!removed)
        {
            Status = "That account is already gone.";
            return;
        }

        _notice = card is null ? "Removed that account." : $"Removed {card.DisplayName}.";
    }

    private async Task CaptureAsync()
    {
        Status = "Reading the Roblox login…";
        var saved = await App.Cookies.CaptureCurrentSessionAsync();
        if (!saved || App.Cookies.User is not { Id: > 0 } user)
        {
            Status = "Roblox is not signed in. Launch it, sign in, then save the login.";
            return;
        }

        _notice = $"Saved {user.DisplayName}.";
        AccountVault.Remember(user.Id, user.Username, user.DisplayName, App.Cookies.GetAuthCookie());
        AccountVault.Select(user.Id);
    }
}
