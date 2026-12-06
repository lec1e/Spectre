using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Froststrap.Integrations;
using Froststrap.UI.ViewModels.Settings;

namespace Froststrap.UI.ViewModels.Setup
{
    public sealed class SetupViewModel : NotifyPropertyChangedViewModel
    {
        public const int PageCount = 5;

        private int _page;
        private bool _shortcutsPrepared;
        private bool _regionsRequested;
        private string _backgroundFilter = "all";
        private IReadOnlyList<RegionChoice> _regionChoices = [];
        private RegionChoice? _selectedRegionChoice;
        private bool _isLoadingRegions;

        public SetupViewModel()
        {
            Languages = Locale.GetLanguages();
            AllBackgrounds = [.. SceneCatalog.All.Select(s => new BackgroundOption(s))];
            Themes = Enum.GetValues<Theme>();

            DesktopIconTask = new ShortcutTask("Desktop", Paths.Desktop, $"{App.BrandName}.lnk");
            StartMenuIconTask = new ShortcutTask("StartMenu", Paths.WindowsStartMenu, $"{App.BrandName}.lnk");
            PlayerIconTask = new ShortcutTask("RobloxPlayer", Paths.Desktop, $"{Strings.LaunchMenu_LaunchRoblox}.lnk", "-player");
            StudioIconTask = new ShortcutTask("RobloxStudio", Paths.Desktop, $"{Strings.LaunchMenu_LaunchRobloxStudio}.lnk", "-studio");
            SettingsIconTask = new ShortcutTask("Settings", Paths.Desktop, $"{Strings.Menu_Title}.lnk", "-settings");
        }

        public event Action<NextAction>? FinishRequested;

        public IReadOnlyList<string> Languages { get; }

        public IReadOnlyList<BackgroundOption> AllBackgrounds { get; }

        public IReadOnlyList<BackgroundOption> BackgroundOptions => _backgroundFilter switch
        {
            "animated" => [.. AllBackgrounds.Where(b => b.IsAnimated)],
            "plain" => [.. AllBackgrounds.Where(b => !b.IsAnimated)],
            _ => AllBackgrounds
        };

        public int AnimatedBackgroundCount => AllBackgrounds.Count(b => b.IsAnimated);

        public int PlainBackgroundCount => AllBackgrounds.Count(b => !b.IsAnimated);

        public bool FilterAll { get => _backgroundFilter == "all"; set { if (value) SetBackgroundFilter("all"); } }

        public bool FilterAnimated { get => _backgroundFilter == "animated"; set { if (value) SetBackgroundFilter("animated"); } }

        public bool FilterPlain { get => _backgroundFilter == "plain"; set { if (value) SetBackgroundFilter("plain"); } }

        public IEnumerable<Theme> Themes { get; }

        public bool IsWindows => OperatingSystem.IsWindows();

        public ShortcutTask DesktopIconTask { get; }
        public ShortcutTask StartMenuIconTask { get; }
        public ShortcutTask PlayerIconTask { get; }
        public ShortcutTask StudioIconTask { get; }
        public ShortcutTask SettingsIconTask { get; }

        public int Page => _page;

        public double Progress => (_page + 1) / (double)PageCount;

        public bool CanGoBack => _page > 0;

        public string NextText => _page == PageCount - 1 ? "Finish" : "Next";

        public bool IsLanguagePage => _page == 0;
        public bool IsAppearancePage => _page == 1;
        public bool IsMatchmakingPage => _page == 2;
        public bool IsShortcutsPage => _page == 3;
        public bool IsFinishPage => _page == 4;

        public string FinishLead => App.IsPlayerInstalled
            ? "Spectre is ready. The next launch uses these settings."
            : "Roblox has not been installed yet. That will happen the next time you launch Roblox with Spectre.";

        public string SelectedLanguage
        {
            get
            {
                string identifier = App.Settings.Prop.Locale;
                if (identifier == "nil" || !Locale.SupportedLocales.TryGetValue(identifier, out string? name))
                    return Strings.Common_SystemDefault;

                return name;
            }
            set
            {
                if (string.IsNullOrEmpty(value))
                    return;

                string? identifier = Locale.SupportedLocales.FirstOrDefault(x => x.Value == value).Key;
                if (identifier == null && value == Strings.Common_SystemDefault)
                    identifier = "nil";

                identifier ??= "nil";
                if (App.Settings.Prop.Locale == identifier)
                    return;

                App.Settings.Prop.Locale = identifier;
                Locale.Set(identifier);
                App.Settings.Save();
                OnPropertyChanged(nameof(SelectedLanguage));
                UI.Elements.Settings.MainWindow.Instance?.ReloadForLanguage();
            }
        }

        public BackgroundOption? SelectedBackground
        {
            get => AllBackgrounds.FirstOrDefault(b => b.Id == SceneCatalog.Get(App.Settings.Prop.BackgroundId).Id);
            set
            {
                if (value is null || App.Settings.Prop.BackgroundId == value.Id)
                    return;

                App.Settings.Prop.BackgroundId = value.Id;
                ThemeManager.ApplyFromSettings();
                OnPropertyChanged(nameof(SelectedBackground));
                OnPropertyChanged(nameof(BackgroundId));
            }
        }

        public string BackgroundId => App.Settings.Prop.BackgroundId;

        public Theme Theme
        {
            get => App.Settings.Prop.Theme;
            set
            {
                if (App.Settings.Prop.Theme == value)
                    return;

                App.Settings.Prop.Theme = value;
                UI.Elements.Base.AvaloniaWindow.ApplyTheme();
                OnPropertyChanged(nameof(Theme));
            }
        }

        public bool EnableBetterMatchmaking
        {
            get => App.Settings.Prop.EnableBetterMatchmaking;
            set
            {
                if (App.Settings.Prop.EnableBetterMatchmaking == value)
                    return;

                App.Settings.Prop.EnableBetterMatchmaking = value;
                OnPropertyChanged(nameof(EnableBetterMatchmaking));
                if (value)
                    _ = EnsureRegionsAsync();
            }
        }

        public bool IsLoadingRegions
        {
            get => _isLoadingRegions;
            private set
            {
                _isLoadingRegions = value;
                OnPropertyChanged(nameof(IsLoadingRegions));
            }
        }

        public IReadOnlyList<RegionChoice> RegionChoices
        {
            get => _regionChoices;
            private set
            {
                _regionChoices = value;
                OnPropertyChanged(nameof(RegionChoices));
            }
        }

        public RegionChoice? SelectedRegionChoice
        {
            get => _selectedRegionChoice;
            set
            {
                if (value is null || _selectedRegionChoice?.Id == value.Id)
                    return;

                _selectedRegionChoice = value;
                App.Settings.Prop.SelectedRegion = value.Id;
                OnPropertyChanged(nameof(SelectedRegionChoice));
            }
        }

        public ICommand BackCommand => new RelayCommand(Back);

        public ICommand NextCommand => new RelayCommand(Next);

        public ICommand LaunchRobloxCommand => new RelayCommand(() => FinishRequested?.Invoke(NextAction.LaunchRoblox));

        public ICommand OpenSettingsCommand => new RelayCommand(() => FinishRequested?.Invoke(NextAction.LaunchSettings));

        private void Back()
        {
            if (_page == 0)
                return;

            SetPage(_page - 1);
        }

        private void Next()
        {
            if (_page >= PageCount - 1)
            {
                FinishRequested?.Invoke(NextAction.Terminate);
                return;
            }

            App.Settings.Save();
            SetPage(_page + 1);
        }

        private void SetPage(int page)
        {
            _page = page;
            if (page == 2)
                _ = EnsureRegionsAsync();
            if (page == 3)
                PrepareShortcuts();

            OnPropertyChanged(nameof(Page));
            OnPropertyChanged(nameof(Progress));
            OnPropertyChanged(nameof(CanGoBack));
            OnPropertyChanged(nameof(NextText));
            OnPropertyChanged(nameof(IsLanguagePage));
            OnPropertyChanged(nameof(IsAppearancePage));
            OnPropertyChanged(nameof(IsMatchmakingPage));
            OnPropertyChanged(nameof(IsShortcutsPage));
            OnPropertyChanged(nameof(IsFinishPage));
        }

        private async Task EnsureRegionsAsync()
        {
            if (_regionsRequested)
                return;

            _regionsRequested = true;
            try
            {
                IsLoadingRegions = true;
                var choices = await MatchmakingRegions.LoadAsync();
                RegionChoices = choices;
                _selectedRegionChoice = MatchmakingRegions.Resolve(choices, App.Settings.Prop.SelectedRegion);
                OnPropertyChanged(nameof(SelectedRegionChoice));
            }
            catch (Exception ex)
            {
                App.Logger.WriteException("SetupViewModel::EnsureRegions", ex);
                RegionChoices = [new RegionChoice(MatchmakingRegions.NearestId, "Nearest")];
                _selectedRegionChoice = RegionChoices[0];
                OnPropertyChanged(nameof(SelectedRegionChoice));
            }
            finally
            {
                IsLoadingRegions = false;
            }
        }

        private void SetBackgroundFilter(string filter)
        {
            if (_backgroundFilter == filter)
                return;

            _backgroundFilter = filter;
            OnPropertyChanged(nameof(FilterAll));
            OnPropertyChanged(nameof(FilterAnimated));
            OnPropertyChanged(nameof(FilterPlain));
            OnPropertyChanged(nameof(BackgroundOptions));
            OnPropertyChanged(nameof(SelectedBackground));
        }

        private void PrepareShortcuts()
        {
            if (_shortcutsPrepared)
                return;

            _shortcutsPrepared = true;
            if (!DesktopIconTask.OriginalState)
                DesktopIconTask.NewState = true;
        }
    }
}
