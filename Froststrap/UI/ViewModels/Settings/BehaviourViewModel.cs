using Froststrap.Integrations;

namespace Froststrap.UI.ViewModels.Settings
{
    public class BehaviourViewModel : NotifyPropertyChangedViewModel
    {
        private IReadOnlyList<RegionChoice> _regionChoices = [];
        private RegionChoice? _selectedRegionChoice;
        private bool _isLoadingRegions = false;

        public BehaviourViewModel()
        {
            App.Cookies.StateChanged += (_, state) =>
                CookieLoadingFailed = state is not (CookieState.Success or CookieState.Unknown);

            _ = LoadAvailableRegionsAsync();
        }

        public static IEnumerable<ProcessPriorityOption> ProcessPriorityOptions => Enum.GetValues<ProcessPriorityOption>();
        public static ProcessPriorityOption SelectedPriority
        {
            get => App.Settings.Prop.SelectedProcessPriority;
            set => App.Settings.Prop.SelectedProcessPriority = value;
        }

        public static bool LaunchAtStartup
        {
            get => App.AppStorage.GetBoolPreset("System.LaunchAtStartup");
            set => App.AppStorage.SetBoolPreset("System.LaunchAtStartup", value);
        }

        public static bool MinimizeToTray
        {
            get => App.AppStorage.GetBoolPreset("System.MinimizeToTray");
            set => App.AppStorage.SetBoolPreset("System.MinimizeToTray", value);
        }

        public static IEnumerable<Enums.AppStoragePresets.Theme> AppThemeOptions => Enum.GetValues<Enums.AppStoragePresets.Theme>();

        public static Enums.AppStoragePresets.Theme SelectedTheme
        {
            get
            {
                string? json = App.AppStorage.GetPreset("UI.Theme");
                if (string.IsNullOrEmpty(json))
                    return Enums.AppStoragePresets.Theme.Dark;

                try
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                    string? themeValue = dict?.Values.FirstOrDefault();
                    return themeValue == "light" ? Enums.AppStoragePresets.Theme.Light : Enums.AppStoragePresets.Theme.Dark;
                }
                catch
                {
                    return Enums.AppStoragePresets.Theme.Dark;
                }
            }
            set
            {
                string userId = App.AppStorage.GetValue("UserId") ?? "0";
                string themeValue = AppStorageManager.ThemeValues[value];
                string themeObject = $"{{\"{userId}\":\"{themeValue}\"}}";
                App.AppStorage.SetPreset("UI.Theme", themeObject);
            }
        }

        public static bool IsAppStorageVisible => App.AppStorage.Loaded;

        public static bool BackgroundUpdates
        {
            get => App.Settings.Prop.BackgroundUpdatesEnabled;
            set => App.Settings.Prop.BackgroundUpdatesEnabled = value;
        }

        public static bool CloseCrashHandler
        {
            get => App.Settings.Prop.AutoCloseCrashHandler;
            set => App.Settings.Prop.AutoCloseCrashHandler = value;
        }

        public static bool ConfirmLaunches
        {
            get => App.Settings.Prop.ConfirmLaunches;
            set => App.Settings.Prop.ConfirmLaunches = value;
        }

        public static IEnumerable<SoftKeyProfile> SoftKeyProfiles => Enum.GetValues<SoftKeyProfile>();

        public bool SoftKeyEnabled
        {
            get => App.Settings.Prop.SoftKeyEnabled;
            set
            {
                App.Settings.Prop.SoftKeyEnabled = value;
                OnPropertyChanged(nameof(SoftKeyEnabled));
            }
        }

        public SoftKeyProfile SoftKeyProfile
        {
            get => App.Settings.Prop.SoftKeyProfile;
            set
            {
                App.Settings.Prop.SoftKeyProfile = value;
                OnPropertyChanged(nameof(SoftKeyProfile));
            }
        }

        public System.Collections.ObjectModel.ObservableCollection<VersionProfile> VersionProfiles => App.Settings.Prop.VersionProfiles;

        public VersionProfile? SelectedVersionProfile
        {
            get => App.Settings.Prop.VersionProfiles.FirstOrDefault(p => p.Id == App.Settings.Prop.ActiveVersionProfileId);
            set
            {
                if (value is null) return;
                App.Settings.Prop.ActiveVersionProfileId = value.Id;
                if (string.IsNullOrEmpty(value.VersionGuid))
                {
                    App.Settings.Prop.UseCustomVersion = false;
                    App.Settings.Prop.CustomVersionGuid = "";
                }
                else
                {
                    App.Settings.Prop.UseCustomVersion = true;
                    App.Settings.Prop.CustomVersionGuid = value.VersionGuid;
                }
                App.Settings.Save();
                OnPropertyChanged(nameof(SelectedVersionProfile));
            }
        }

        public bool ShowVersionPickerOnLaunch
        {
            get => App.Settings.Prop.ShowVersionPickerOnLaunch;
            set => App.Settings.Prop.ShowVersionPickerOnLaunch = value;
        }

        public bool ForceLiveChannel
        {
            get => App.Settings.Prop.ForceLiveChannel;
            set => App.Settings.Prop.ForceLiveChannel = value;
        }

        public bool MultiInstanceEnabled
        {
            get => App.Settings.Prop.MultiInstanceEnabled;
            set => App.Settings.Prop.MultiInstanceEnabled = value;
        }

        public bool EnablePrivacyMode
        {
            get => App.Settings.Prop.EnablePrivacyMode;
            set => App.Settings.Prop.EnablePrivacyMode = value;
        }

        public bool EnableVipServerPrompt
        {
            get => App.Settings.Prop.EnableVipServerPrompt;
            set => App.Settings.Prop.EnableVipServerPrompt = value;
        }

        public static bool CookieLoadingFinished => true;

        public bool CookieAccess
        {
            get => App.Settings.Prop.AllowCookieAccess;
            set
            {
                App.Settings.Prop.AllowCookieAccess = value;
                if (value)
                    Task.Run(App.Cookies.LoadCookies);

                OnPropertyChanged(nameof(CookieAccess));
            }
        }

        private bool _cookieLoadingFailed;
        public bool CookieLoadingFailed
        {
            get => _cookieLoadingFailed;
            set
            {
                _cookieLoadingFailed = value;
                OnPropertyChanged(nameof(CookieLoadingFailed));
            }
        }

        public bool EnableBetterMatchmaking
        {
            get => App.Settings.Prop.EnableBetterMatchmaking;
            set
            {
                App.Settings.Prop.EnableBetterMatchmaking = value;
                OnPropertyChanged(nameof(EnableBetterMatchmaking));
            }
        }

        public static bool JoinSmallerServer
        {
            get => App.Settings.Prop.JoinSmallerServer;
            set => App.Settings.Prop.JoinSmallerServer = value;
        }

        public static int MaxServerCheck
        {
            get => App.Settings.Prop.MaxServerCheck;
            set => App.Settings.Prop.MaxServerCheck = value;
        }

        public static int BestRegionAmounts
        {
            get => App.Settings.Prop.BestRegionAmounts;
            set => App.Settings.Prop.BestRegionAmounts = value;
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

        public bool IsLoadingRegions
        {
            get => _isLoadingRegions;
            set
            {
                _isLoadingRegions = value;
                OnPropertyChanged(nameof(IsLoadingRegions));
            }
        }

        private async Task LoadAvailableRegionsAsync()
        {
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
                App.Logger.WriteException("BehaviourViewModel::LoadAvailableRegions", ex);
                RegionChoices = [new RegionChoice(MatchmakingRegions.NearestId, "Nearest")];
                _selectedRegionChoice = RegionChoices[0];
                OnPropertyChanged(nameof(SelectedRegionChoice));
            }
            finally
            {
                IsLoadingRegions = false;
            }
        }

        public static CleanerOptions SelectedCleanUpMode
        {
            get => App.Settings.Prop.CleanerOptions;
            set => App.Settings.Prop.CleanerOptions = value;
        }

        public IEnumerable<CleanerOptions> CleanerOptions { get; } = CleanerOptionsEx.Selections;

        public static CleanerOptions CleanerOption
        {
            get => App.Settings.Prop.CleanerOptions;
            set
            {
                App.Settings.Prop.CleanerOptions = value;
            }
        }

        private readonly List<string> CleanerItems = App.Settings.Prop.CleanerDirectories;

        public bool CleanerLogs
        {
            get => CleanerItems.Contains("RobloxLogs");
            set
            {
                if (value)
                    CleanerItems.Add("RobloxLogs");
                else
                    CleanerItems.Remove("RobloxLogs");
            }
        }

        public bool CleanerCache
        {
            get => CleanerItems.Contains("RobloxCache");
            set
            {
                if (value)
                    CleanerItems.Add("RobloxCache");
                else
                    CleanerItems.Remove("RobloxCache");
            }
        }

        public bool CleanerFroststrap
        {
            get => CleanerItems.Contains("FroststrapLogs");
            set
            {
                if (value)
                    CleanerItems.Add("FroststrapLogs");
                else
                    CleanerItems.Remove("FroststrapLogs");
            }
        }
    }
}