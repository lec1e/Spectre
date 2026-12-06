using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Froststrap.AppData;
using Froststrap.Integrations;
using Froststrap.UI.Elements.Base;
using Microsoft.Win32;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Froststrap;

public partial class App : Application
{
    private const string MockReleaseTagEnvironmentVariable = "MOCK_RELEASE_TAG";
    private const string MockCurrentVersionEnvironmentVariable = "MOCK_CURRENT_VERSION";

#if QA_BUILD
    public const string ProjectName = "Eclipse-QA";
#else
    public const string ProjectName = "Eclipse";
#endif
    /// <summary>Visible product name in chrome. Install folder stays <see cref="ProjectName"/>.</summary>
    public const string BrandName = "Spectre";
    /// <summary>Windows executable file name without extension.</summary>
    public const string ExecutableName = "Spectre";
    /// <summary>Windows toast / Start Menu identity. Must match Program.WithAppNotifications.</summary>
    public const string AppUserModelId = "Spectre.Spectre";
    public const string ProjectOwner = "lec1e";
    public const string ProjectRepository = "lec1e/Spectre";
    public const string ProjectDownloadLink = "https://github.com/lec1e/Spectre/releases";
    public const string ProjectHelpLink = "https://github.com/lec1e/Spectre";
    public const string ProjectSupportLink = "https://github.com/lec1e/Spectre/issues/new";
    public const string ProjectRemoteDataLink = "https://raw.githubusercontent.com/RealMeddsam/config/refs/heads/main/Data.json";

    public const string LiveBuiltInProfileId = "live-builtin";

    public static string RobloxPlayerAppName => OperatingSystem.IsMacOS() ? "RobloxPlayer.app" : "RobloxPlayerBeta.exe";
    public static string RobloxStudioAppName => OperatingSystem.IsMacOS() ? "RobloxStudio.app" : "RobloxStudioBeta.exe";

    // simple shorthand for extremely frequently used and long string - this goes under HKCU
    public const string UninstallKey = $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{ProjectName}";

    public const string ApisKey = $"Software\\{ProjectName}";
    public static LaunchSettings LaunchSettings { get; private set; } = null!;

    public static readonly BuildMetadataAttribute BuildMetadata = Assembly.GetExecutingAssembly().GetCustomAttribute<BuildMetadataAttribute>()!;

    public static readonly string Version = FormatVersion(Assembly.GetExecutingAssembly().GetName().Version);

    private static string FormatVersion(Version? version)
    {
        if (version is null)
            return "0.0.0";

        if (version.Revision > 0)
            return version.ToString();

        var build = version.Build < 0 ? 0 : version.Build;
        return $"{version.Major}.{version.Minor}.{build}";
    }

    public static Bootstrapper? Bootstrapper { get; set; } = null!;

    public FroststrapRichPresence RichPresence { get; private set; } = null!;

    public static bool IsActionBuild => !String.IsNullOrEmpty(BuildMetadata.CommitRef);

    public static bool IsProductionBuild => IsActionBuild && BuildMetadata.CommitRef.StartsWith("tag", StringComparison.Ordinal);

    public static string? MockReleaseTag => GetEnvironmentVariable(MockReleaseTagEnvironmentVariable);

    public static bool IsMockReleaseEnabled => !string.IsNullOrWhiteSpace(MockReleaseTag);

    public static string? MockCurrentVersion => GetEnvironmentVariable(MockCurrentVersionEnvironmentVariable);

    public static string GetUpdateCheckVersion() => MockCurrentVersion ?? Version;

    public static bool IsPlayerInstalled => PlayerData.IsInstalled;

    public static bool IsStudioInstalled => StudioData.IsInstalled;

    public static int CountOwnProcesses()
    {
        var ids = new HashSet<int>();
        foreach (string name in new[] { ExecutableName, ProjectName, "Eclipse", "Eclipse-QA", "Froststrap" })
        {
            try
            {
                foreach (var process in Process.GetProcessesByName(name))
                    ids.Add(process.Id);
            }
            catch
            {
                // ignore access failures
            }
        }

        return ids.Count;
    }

    public static readonly RobloxPlayerData PlayerData = new();

    public static readonly RobloxStudioData StudioData = new();

    public static readonly MD5 MD5Provider = MD5.Create();

    public static readonly Logger Logger = new();

    public static readonly Dictionary<string, BaseTask> PendingSettingTasks = [];

    // Disambiguate Settings so we use the persistable Settings (Bloxstrap.Models.Persistable.Settings),
    // not the auto-generated Properties.Settings which doesn't contain the clicker fields.
    public static readonly JsonManager<Settings> Settings = new();

    public static readonly JsonManager<State> State = new();

    public static readonly AppStorageManager AppStorage = new();

    public static readonly SoberSettingsManager SoberSettings = new();

    public static readonly LazyJsonManager<DistributionState> PlayerState = new(nameof(PlayerState));

    public static readonly LazyJsonManager<DistributionState> StudioState = new(nameof(StudioState));

    public static readonly RemoteDataManager RemoteData = new();

    public static readonly FastFlagManager FastFlags = new();

    public static readonly GBSEditor GlobalSettings = new();

    public static readonly CookiesManager Cookies = new();

    public static readonly HttpClient HttpClient = new(new HttpClientLoggingHandler(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }));

    private static bool _showingExceptionDialog = false;

    private static string? GetEnvironmentVariable(params string[] names)
    {
        foreach (string name in names)
        {
            string? value = Environment.GetEnvironmentVariable(name);

            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }

        return null;
    }

    private async void OnUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex) await FinalizeExceptionHandling(ex);
    }

    private async void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        await FinalizeExceptionHandling(e.Exception);
    }

    public static void Terminate(ErrorCode exitCode = ErrorCode.ERROR_SUCCESS)
    {
        int exitCodeNum = (int)exitCode;

        Logger.WriteLine("App::Terminate", $"Terminating with exit code {exitCodeNum} ({exitCode})");

        try
        {
            if (OperatingSystem.IsWindows())
                Froststrap.Utility.BanAsync.IdentityPipeline.HandleProcessExit();
        }
        catch { }

        Environment.Exit(exitCodeNum);
    }

    private static List<Style>? _disableAnimationStyles;

    public static void ApplyAnimationSettings()
    {
        var app = Application.Current;
        if (app == null) return;

        RemoveAnimationSettings();

        var styleTransitions = new Style(x => x.Is<Control>());
        styleTransitions.Setters.Add(new Setter(Animatable.TransitionsProperty, null));
        _disableAnimationStyles = [styleTransitions];
        app.Styles.Add(styleTransitions);

        Logger.WriteLine("App::ApplyAnimationSettings", "Animations disabled globally");
    }

    public static void RemoveAnimationSettings()
    {
        var app = Application.Current;
        if (app == null || _disableAnimationStyles == null) return;

        foreach (var style in _disableAnimationStyles)
            app.Styles.Remove(style);
        _disableAnimationStyles = null;
    }

    public static void SoftTerminate(ErrorCode exitCode = ErrorCode.ERROR_SUCCESS)
    {
        int exitCodeNum = (int)exitCode;

        Logger.WriteLine("App::SoftTerminate", $"Terminating with exit code {exitCodeNum} ({exitCode})");

        Dispatcher.UIThread.Invoke(() =>
        {

            if (OperatingSystem.IsWindows())
            {
                try { Froststrap.Utility.BanAsync.IdentityPipeline.HandleProcessExit(); }
                catch { }
            }

            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.Shutdown((int)exitCode);
        });
    }

    async void GlobalExceptionHandler(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;

        Logger.WriteLine("App::GlobalExceptionHandler", "An exception occurred");

        await FinalizeExceptionHandling(e.Exception);
    }

    public static async Task FinalizeExceptionHandling(AggregateException ex)
    {
        foreach (var innerEx in ex.InnerExceptions)
            Logger.WriteException("App::FinalizeExceptionHandling", innerEx);

        await FinalizeExceptionHandling(ex.GetBaseException(), false);
    }

    public static async Task FinalizeExceptionHandling(Exception ex, bool log = true)
    {
        if (log)
            Logger.WriteException("App::FinalizeExceptionHandling", ex);

        // IOException wrapping SocketException(125 = ECANCELED). This is normal shutdown, not an error.
        if (ex is IOException && ex.InnerException is System.Net.Sockets.SocketException se && se.ErrorCode == 125)
        {
            Logger.WriteLine("App::FinalizeExceptionHandling", "Ignoring expected cancellation IOException on shutdown (ECANCELED).");
            return;
        }

        // Also swallow bare OperationCanceledException — these are always intentional cancellations.
        if (ex is OperationCanceledException)
        {
            Logger.WriteLine("App::FinalizeExceptionHandling", "Ignoring OperationCanceledException on shutdown.");
            return;
        }

        if (_showingExceptionDialog)
            return;

        _showingExceptionDialog = true;

        if (Bootstrapper?.Dialog != null)
        {
            if (Bootstrapper.Dialog.TaskbarProgressValue == 0)
                Bootstrapper.Dialog.TaskbarProgressValue = 1; // make sure it's visible

            Bootstrapper.Dialog.TaskbarProgressState = TaskbarItemProgressState.Error;
        }

        if (IsNetworkException(ex))
        {
            await Frontend.ShowConnectivityDialog(
                Strings.Dialog_Connectivity_UnableToConnect,
                "Internet",
                MessageBoxImage.Error,
                ex
            );
        }
        else
        {
            await Frontend.ShowExceptionDialog(ex);
        }

        Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
    }

    private static bool IsNetworkException(Exception? ex)
    {
        while (ex is not null)
        {
            if (ex is HttpRequestException ||
                ex is System.Net.Sockets.SocketException ||
                ex is WebException ||
                ex is TaskCanceledException)
            {
                return true;
            }
            ex = ex.InnerException;
        }
        return false;
    }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Utility.ThemeManager.Apply(Utility.ThemeManager.FromScene(Utility.SceneCatalog.Get(null)), null, null);

        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    public static FroststrapRichPresence? FrostRPC
    {
        get => (Current as App)?.RichPresence;
        set { if (Current is App app) app.RichPresence = value!; }
    }

    public static async Task<GithubRelease?> GetLatestRelease(bool includePreRelease = false)
    {
        const string LOG_IDENT = "App::GetLatestRelease";

        try
        {
            if (IsMockReleaseEnabled)
            {
                string mockTag = MockReleaseTag ?? "v0.0.0-mock";
                Logger.WriteLine(LOG_IDENT, $"Using mocked release {mockTag}");
                return new GithubRelease
                {
                    TagName = mockTag,
                    Name = mockTag,
                    Body = "Mock release",
                    Prerelease = true,
                    CreatedAt = DateTime.UtcNow.ToString("o"),
                    Assets = []
                };
            }

            string url = includePreRelease
                ? $"https://api.github.com/repos/{ProjectRepository}/releases"
                : $"https://api.github.com/repos/{ProjectRepository}/releases/latest";

            if (includePreRelease)
            {
                var releases = await Http.GetJson<List<GithubRelease>>(new Uri(url));
                if (releases is null || releases.Count == 0)
                {
                    Logger.WriteLine(LOG_IDENT, "No releases found");
                    return null;
                }
                return releases[0];
            }
            else
            {
                return await Http.GetJson<GithubRelease>(new Uri(url));
            }
        }
        catch (Exception ex)
        {
            Logger.WriteException(LOG_IDENT, ex);
            return null;
        }
    }

    public override async void OnFrameworkInitializationCompleted()
    {
        const string LOG_IDENT = "App::OnStartup";

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Logger.WriteLine(LOG_IDENT, $"Starting {BrandName} v{Version}");
            Logger.WriteLine(LOG_IDENT, $"OS Description: {RuntimeInformation.OSDescription}");
            Logger.WriteLine(LOG_IDENT, $"OS Architecture: {RuntimeInformation.OSArchitecture}");

            var userAgent = new StringBuilder($"{BrandName}/{Version}");

            if (IsActionBuild)
            {
                Logger.WriteLine(LOG_IDENT, $"Compiled {BuildMetadata.Timestamp.ToFriendlyString()} from commit {BuildMetadata.CommitHash} ({BuildMetadata.CommitRef})");
                userAgent.Append(IsProductionBuild ? " (Production)" : $" (Artifact {BuildMetadata.CommitHash}, {BuildMetadata.CommitRef})");
            }
            else
            {
                Logger.WriteLine(LOG_IDENT, $"Compiled {BuildMetadata.Timestamp.ToFriendlyString()}");
#if QA_BUILD
                userAgent.Append(" (QA)");
#else
                userAgent.Append($" (Build {Convert.ToBase64String(Encoding.UTF8.GetBytes(BuildMetadata.Machine))})");
#endif
            }

            Logger.WriteLine(LOG_IDENT, $"Loaded from {Paths.Process}");

            HttpClient.Timeout = TimeSpan.FromSeconds(60);
            if (HttpClient.DefaultRequestHeaders.UserAgent.Count == 0)
                HttpClient.DefaultRequestHeaders.Add("User-Agent", userAgent.ToString());

            LaunchSettings = new LaunchSettings(Environment.GetCommandLineArgs());

            if (OperatingSystem.IsWindows())
            {
                AppDomain.CurrentDomain.ProcessExit += (_, _) =>
                {
                    try { Froststrap.Utility.BanAsync.IdentityPipeline.HandleProcessExit(); }
                    catch { }
                };
            }

            string? installLocation = null;
            bool fixInstallLocation = false;

            if (OperatingSystem.IsWindows())
            {
                using var uninstallKey = Registry.CurrentUser.OpenSubKey(UninstallKey);
                if (uninstallKey?.GetValue("InstallLocation") is string installLocValue)
                {
                    if (Directory.Exists(installLocValue))
                    {
                        installLocation = installLocValue;
                    }
                    else
                    {
                        var match = Regex.Match(installLocValue, @"^[a-zA-Z]:\\Users\\([^\\]+)", RegexOptions.IgnoreCase);
                        if (match.Success)
                        {
                            string newLocation = installLocValue.Replace(match.Value, Paths.UserProfile, StringComparison.InvariantCultureIgnoreCase);
                            if (Directory.Exists(newLocation))
                            {
                                installLocation = newLocation;
                                fixInstallLocation = true;
                            }
                        }
                    }
                }
            }

            // Already living under %LOCALAPPDATA%\Eclipse counts as installed
            if (installLocation == null && Directory.GetParent(Paths.Process)?.FullName is string processParent)
            {
                string defaultRoot = Path.Combine(Paths.LocalAppData, ProjectName);
                if (string.Equals(
                        Path.GetFullPath(processParent).TrimEnd(Path.DirectorySeparatorChar),
                        Path.GetFullPath(defaultRoot).TrimEnd(Path.DirectorySeparatorChar),
                        StringComparison.OrdinalIgnoreCase))
                {
                    installLocation = defaultRoot;
                    fixInstallLocation = true;
                }
            }

            if (installLocation == null && Directory.GetParent(Paths.Process)?.FullName is string processDir)
            {
                var files = Directory.GetFiles(processDir).Select(Path.GetFileName).ToArray();
                if (files.Length <= 3 && files.Contains("Settings.json") && files.Contains("State.json"))
                {
                    installLocation = processDir;
                    fixInstallLocation = true;
                }
            }

            if (fixInstallLocation && installLocation != null && OperatingSystem.IsWindows())
            {
                var repairInstaller = new Installer
                {
                    InstallLocation = installLocation,
                    IsImplicitInstall = true
                };

                if (repairInstaller.CheckInstallLocation())
                {
                    Logger.WriteLine(LOG_IDENT, $"Repairing install registration at '{installLocation}'");
                    Logger.Initialize(true);
                    await repairInstaller.DoInstall();
                }
                else
                {
                    installLocation = null;
                }
            }

            if (installLocation == null)
            {
                if (LaunchSettings.UninstallFlag.Active)
                {
                    // Uninstall without a registry InstallLocation — still wipe the default root.
                    // Do NOT call DoInstall here or we'd re-create the app during uninstall.
                    installLocation = Path.Combine(Paths.LocalAppData, ProjectName);
                    Paths.Initialize(installLocation);
                    Logger.Initialize(true);
                    Logger.WriteLine(LOG_IDENT, $"Uninstall with no registry location — targeting '{installLocation}'");
                }
                else if (OperatingSystem.IsWindows())
                {
                    // First run: install into %LOCALAPPDATA%\Eclipse like Froststrap
                    Logger.Initialize(true);
                    Logger.WriteLine(LOG_IDENT, "Not installed — installing to LocalAppData");

                    var installer = new Installer();
                    if (!installer.CheckInstallLocation())
                    {
                        Logger.WriteLine(LOG_IDENT, $"Install location invalid: {installer.InstallLocationError}");
                        await Frontend.ShowMessageBox(
                            $"Spectre could not be installed.\n\n{installer.InstallLocationError}",
                            MessageBoxImage.Error);
                        Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
                        return;
                    }

                    await installer.DoInstall();
                }
                else
                {
                    installLocation = Directory.GetParent(Paths.Process)?.FullName;
                    if (string.IsNullOrWhiteSpace(installLocation))
                    {
                        Logger.Initialize(true);
                        Logger.WriteLine(LOG_IDENT, "No install location could be resolved, terminating.");
                        Terminate();
                        return;
                    }

                    Paths.Initialize(installLocation);
                    Logger.Initialize(LaunchSettings.UninstallFlag.Active);

                    if (OperatingSystem.IsLinux() && Paths.Process != Paths.Application)
                    {
                        string escapedProcessPath = Paths.Process.Replace("\"", "\\\"");
                        string launcherScript = $"#!/bin/sh\nexec \"{escapedProcessPath}\" \"$@\"\n";
                        bool needsUpdate = !File.Exists(Paths.Application)
                            || File.ReadAllText(Paths.Application) != launcherScript;
                        if (needsUpdate)
                            File.WriteAllText(Paths.Application, launcherScript);
                        Process.Start("chmod", $"+x \"{Paths.Application}\"")?.WaitForExit();
                    }
                }
            }
            else
            {
                Paths.Initialize(installLocation);

                if (Paths.Process != Paths.Application && !File.Exists(Paths.Application))
                {
                    try { File.Copy(Paths.Process, Paths.Application); }
                    catch (Exception ex)
                    {
                        Logger.WriteLine(LOG_IDENT, $"Failed to copy executable into install folder: {ex.Message}");
                    }
                }

                Logger.Initialize(LaunchSettings.UninstallFlag.Active);
            }

            if (!Logger.Initialized && !Logger.NoWriteMode)
            {
                Logger.WriteLine(LOG_IDENT, "Possible duplicate launch detected, terminating.");
                Terminate();
                return;
            }

            _ = Task.Run(RemoteData.LoadData);
            Settings.Load();
            if (!LaunchSettings.UninstallFlag.Active)
                Installer.PresentAsSpectre();
            // Title-change feature removed from UI; force off for existing installs.
            if (Settings.Prop.AutoChangeTitle)
            {
                Settings.Prop.AutoChangeTitle = false;
                Settings.Save();
            }
            State.Load();
            RobloxInstallListener.Start();
            Froststrap.Utility.InstallSession.Watch();
            FastFlags.Load();
            AppStorage.Load();
            GlobalSettings.Load();

            if (OperatingSystem.IsLinux())
                SoberSettings.Load();

            if (Settings.Prop.Theme > Theme.Custom)
            {
                Settings.Prop.Theme = Theme.Dark;
                Settings.Save();
            }

            if (OperatingSystem.IsWindows() && Settings.Prop.Locale == "nil")
            {
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey("Software\\Eclipse");
                    if (key != null)
                    {
                        string? lang = key.GetValue("Language") as string;
                        if (!string.IsNullOrEmpty(lang))
                        {
                            Settings.Prop.Locale = lang;
                            Locale.Set(lang);
                            Settings.Save();
                            key.DeleteValue("Language", false);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.WriteLine("App::OnFrameworkInitializationCompleted", $"Failed to read installer language: {ex.Message}");
                }
            }

            AvaloniaWindow.ApplyTheme();
            Locale.Set(Settings.Prop.Locale);

            if (Settings.Prop.DisableAnimations)
                ApplyAnimationSettings();

            MigrateVersionProfilesIfNeeded();

            await Installer.RunMigrations();

            // Never self-update or re-register while uninstalling — that races cleanup and can
            // leave Apps & features / LocalAppData looking "still installed".
            bool isUninstalling = LaunchSettings.UninstallFlag.Active;

            if (!isUninstalling && !LaunchSettings.BypassUpdateCheck && !OperatingSystem.IsLinux())
                await Installer.HandleUpgrade();

            if (!isUninstalling && Settings.Prop.AllowCookieAccess)
                await Task.Run(Cookies.LoadCookies);

            if (OperatingSystem.IsWindows())
            {
                if (!isUninstalling)
                {
                    WindowsRegistry.RegisterApis();
                    WindowsRegistry.RegisterUninstallEntry();
                }

                try
                {
                    string iconPath = Program.ExtractToTemp("Spectre.ico", "SpectreNotify.ico");
                    string iconUri = new Uri(iconPath).AbsoluteUri;

                    using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + AppUserModelId))
                    {
                        key.SetValue("DisplayName", App.BrandName);
                        key.SetValue("IconUri", iconUri);
                        key.SetValue("IconBackgroundColor", "1A060A");
                    }

                    Logger.WriteLine("App::OnFrameworkInitializationCompleted", $"Registered Spectre notifications with icon {iconPath}");
                }
                catch (Exception ex)
                {
                    Logger.WriteLine("App::OnFrameworkInitializationCompleted", $"Failed to register app: {ex.Message}");
                }
            }
            else if (OperatingSystem.IsLinux())
            {
                if (!isUninstalling)
                    LinuxRegistry.RegisterAll();
            }

            if (isUninstalling
                && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime uninstallDesktop)
            {
                uninstallDesktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            }

            PlatformSettings?.ColorValuesChanged += (sender, args) =>
            {
                Dispatcher.UIThread.InvokeAsync(() =>
                {
                    AvaloniaWindow.ApplyTheme();
                });
            };

            await LaunchHandler.ProcessLaunchArgs();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void MigrateVersionProfilesIfNeeded()
    {
        const string LOG_IDENT = "App::MigrateVersionProfilesIfNeeded";

        try
        {
            if (Settings.Prop.VersionProfiles.Count > 0)
                return;

            Settings.Prop.VersionProfiles.Add(new VersionProfile
            {
                Id = LiveBuiltInProfileId,
                Name = "Latest LIVE",
                VersionGuid = "",
                IsBuiltIn = true
            });

            if (Settings.Prop.UseCustomVersion && VersionGuidValidator.IsWellFormed(Settings.Prop.CustomVersionGuid))
            {
                var migrated = new VersionProfile
                {
                    Name = "Migrated pin",
                    VersionGuid = Settings.Prop.CustomVersionGuid
                };
                Settings.Prop.VersionProfiles.Add(migrated);
                Settings.Prop.ActiveVersionProfileId = migrated.Id;
                Logger.WriteLine(LOG_IDENT, $"Migrated existing pin {Settings.Prop.CustomVersionGuid} into profile {migrated.Id}");
            }
            else
            {
                Settings.Prop.ActiveVersionProfileId = LiveBuiltInProfileId;
            }

            Settings.Save();
            Logger.WriteLine(LOG_IDENT, $"Seeded VersionProfiles; active = {Settings.Prop.ActiveVersionProfileId}");
        }
        catch (Exception ex)
        {
            Logger.WriteException(LOG_IDENT, ex);
        }
    }
}