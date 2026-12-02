using Microsoft.Win32;
using System.Diagnostics;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.IO;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json.Serialization;
using System.Windows.Threading;
using Velopack;
using Velopack.Sources;
namespace DroidBox.Windows;
public partial class MainWindow : Window
{
    private CancellationTokenSource? _inspection;
    private string? _selectedApkPath;
    private string? _runtimePath;
    private Process? _activeRuntimeProcess;
    private UpdateManager? _updateManager;
    private bool _updateCheckRunning;
    private bool _runtimeUpdateCheckRunning;
    private bool _runtimeManaged;
    private DispatcherTimer? _runtimeUpdateTimer;
    private readonly RuntimeUpdateService _runtimeUpdateService = new();
    private bool _isFullscreen;
    private WindowState _windowedState = WindowState.Maximized;
    private Rect _windowedBounds;
    private WindowStyle _windowedStyle;
    private ResizeMode _windowedResizeMode;
    private double _windowedCaptionHeight = 42;
    private Thickness _windowedResizeBorder = new(7);
    private readonly ObservableCollection<ApkLibraryEntry> _apps = new();
    private ICollectionView? _appView;
    private static string LibraryDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroidBox", "Apps");
    private static string LibraryIndexPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroidBox", "apps.json");
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        try
        {
            var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            int dark = 1, mica = 2, rounded = 2;
            _ = DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
            _ = DwmSetWindowAttribute(handle, 38, ref mica, sizeof(int));
            _ = DwmSetWindowAttribute(handle, 33, ref rounded, sizeof(int));
        }
        catch { /* Native window effects are optional; keep the app usable on older Windows builds. */ }
    }
    private static ImageSource CreateAppIcon()
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(91, 72, 207)), new Pen(new SolidColorBrush(Color.FromRgb(174, 153, 255)), 2), new Rect(2, 2, 60, 60), 17, 17);
            var text = new FormattedText("N", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI Black"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal),
                39, Brushes.White, 1.0);
            dc.DrawText(text, new Point((64 - text.Width) / 2, (64 - text.Height) / 2 - 1));
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(102, 244, 214)), null, new Point(51, 13), 4, 4);
        }
        var bitmap = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow(_runtimePath) { Owner = this };
        about.ShowDialog();
    }

    private void MinimizeWindow_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeWindow_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }
    private void CloseWindow_Click(object sender, RoutedEventArgs e) => Close();
    private void ToggleFullscreenButton_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();
    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11) { ToggleFullscreen(); e.Handled = true; return; }
        if (e.Key == Key.Escape && _isFullscreen) { ToggleFullscreen(); e.Handled = true; return; }
        if (_isFullscreen && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.M)
        {
            FullscreenControls.Visibility = FullscreenControls.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            e.Handled = true;
        }
    }
    private void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _windowedState = WindowState;
            _windowedBounds = new Rect(Left, Top, Width, Height);
            _windowedStyle = WindowStyle;
            _windowedResizeMode = ResizeMode;
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            Left = 0; Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
            WindowChromeBar.Visibility = Visibility.Collapsed;
            WindowRootGrid.RowDefinitions[0].Height = new GridLength(0);
            var chrome = WindowChrome.GetWindowChrome(this);
            if (chrome is not null)
            {
                _windowedCaptionHeight = chrome.CaptionHeight;
                _windowedResizeBorder = chrome.ResizeBorderThickness;
                chrome.CaptionHeight = 0;
                chrome.ResizeBorderThickness = new Thickness(0);
            }
            FullscreenControls.Visibility = Visibility.Collapsed;
            _isFullscreen = true;
        }
        else
        {
            Topmost = false;
            WindowStyle = _windowedStyle;
            ResizeMode = _windowedResizeMode;
            WindowChromeBar.Visibility = Visibility.Visible;
            WindowRootGrid.RowDefinitions[0].Height = new GridLength(42);
            var chrome = WindowChrome.GetWindowChrome(this);
            if (chrome is not null)
            {
                chrome.CaptionHeight = _windowedCaptionHeight;
                chrome.ResizeBorderThickness = _windowedResizeBorder;
            }
            FullscreenControls.Visibility = Visibility.Collapsed;
            Left = _windowedBounds.Left; Top = _windowedBounds.Top;
            Width = _windowedBounds.Width; Height = _windowedBounds.Height;
            WindowState = _windowedState;
            _isFullscreen = false;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_activeRuntimeProcess is { HasExited: false } process)
        {
            var choice = MessageBox.Show(
                "An Android app is still running. Stop its runtime and close NKK DroidBox?",
                "Android app is running",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (choice != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                return;
            }

            try
            {
                // Prevent the Exited callback from updating a window that is closing.
                _activeRuntimeProcess = null;
                process.Kill(entireProcessTree: true);
                if (!process.WaitForExit(5000))
                {
                    _activeRuntimeProcess = process;
                    e.Cancel = true;
                    MessageBox.Show(
                        "The Android runtime did not stop within five seconds. DroidBox will stay open so you can try Stop again.",
                        "Runtime is still stopping",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
                AppLog.Info("Stopped the active Android runtime because the user closed DroidBox.");
                process.Dispose();
            }
            catch (Exception ex)
            {
                _activeRuntimeProcess = process;
                e.Cancel = true;
                AppLog.Error("Could not stop the Android runtime while closing DroidBox.", ex);
                MessageBox.Show(
                    "DroidBox could not stop the Android runtime. The window will remain open.\n\n" + ex.Message,
                    "Could not stop runtime",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }
        }

        base.OnClosing(e);
    }

    private static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroidBox", "settings.json");
    public MainWindow()
    {
        AppLog.Info("MainWindow constructor started.");
        InitializeComponent();
        AppLog.Info("MainWindow XAML initialized.");
        Icon = CreateAppIcon();
        Loaded += (_, _) => BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(420)));
        _appView = CollectionViewSource.GetDefaultView(_apps);
        _appView.SortDescriptions.Add(new SortDescription(nameof(ApkLibraryEntry.DisplayName), ListSortDirection.Ascending));
        AppLibraryList.ItemsSource = _appView;
        AppLog.Info("Loading saved APK library.");
        LoadAppLibrary();
        AppLog.Info("Loading runtime settings.");
        LoadRuntimeSettings();
        RefreshOverviewCards();
        AppLog.Info("Launcher constructor completed.");
        Loaded += async (_, _) =>
        {
            await CheckForUpdatesAsync();
            await CheckForRuntimeUpdatesAsync();
            _runtimeUpdateTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
            _runtimeUpdateTimer.Tick += async (_, _) => await CheckForRuntimeUpdatesAsync();
            _runtimeUpdateTimer.Start();
        };
    }

    private async void CheckForUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        await CheckForUpdatesAsync();
        await CheckForRuntimeUpdatesAsync();
    }

    private async Task CheckForUpdatesAsync()
    {
        if (_updateCheckRunning) return;
        _updateCheckRunning = true;
        try
        {
            _updateManager ??= new UpdateManager(
                new GithubSource("https://github.com/nkrishnakarthik2007-hash/DroidBox", accessToken: null, prerelease: false));

            if (!_updateManager.IsInstalled)
            {
                UpdateStatusText.Text = "Portable build · automatic updates are available in the Setup installation.";
                return;
            }

            UpdateStatusText.Text = "Checking GitHub for updates…";
            var update = await _updateManager.CheckForUpdatesAsync();
            if (update is null)
            {
                var currentVersion = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "current version";
                UpdateStatusText.Text = $"You're up to date · v{currentVersion} · checked just now";
                return;
            }

            var version = update.TargetFullRelease.Version.ToString();
            // Download in the background automatically; only ask before restarting the user's app.
            UpdateStatusText.Text = $"DroidBox {version} found. Downloading update… 0%";
            await _updateManager.DownloadUpdatesAsync(update, percent =>
                Dispatcher.Invoke(() => UpdateStatusText.Text = $"Downloading update… {percent}%"));

            var answer = MessageBox.Show(
                $"DroidBox {version} has been downloaded. Restart now to finish updating? Your APKs, settings and logs are stored separately from application files.",
                "DroidBox update ready", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (answer == MessageBoxResult.Yes)
            {
                UpdateStatusText.Text = "Applying update and restarting DroidBox…";
                _updateManager.ApplyUpdatesAndRestart(update.TargetFullRelease);
            }
            else
            {
                UpdateStatusText.Text = $"Update {version} is ready. Restart DroidBox when convenient to apply it.";
            }
        }
        catch (Exception ex)
        {
            var details = ex.ToString();
            var dnsFailure = details.Contains("No such host is known", StringComparison.OrdinalIgnoreCase)
                || details.Contains("Name or service not known", StringComparison.OrdinalIgnoreCase)
                || details.Contains("api.github.com", StringComparison.OrdinalIgnoreCase)
                    && details.Contains("host", StringComparison.OrdinalIgnoreCase);
            var message = dnsFailure
                ? "Windows could not find GitHub's server address (api.github.com). Check that other websites open, then try again. If GitHub's website works but updates still fail, your DNS, VPN, proxy or firewall may be blocking GitHub's API. Your installed apps and data have not been changed."
                : "DroidBox could not check GitHub for updates. Check your internet connection and try again. Your installed apps and data have not been changed.";
            UpdateStatusText.Text = dnsFailure
                ? "GitHub address could not be resolved. Check your network and retry."
                : "Update check unavailable. You can try again later.";
            // Keep update feedback inside the dashboard; avoid blocking modal pop-ups.
            AppLog.Warning("Update check failed: " + ex.Message);
        }
        finally
        {
            _updateCheckRunning = false;
        }
    }
    private async Task CheckForRuntimeUpdatesAsync()
    {
        if (_runtimeUpdateCheckRunning || !_runtimeManaged) return;
        _runtimeUpdateCheckRunning = true;
        try
        {
            UpdateStatusText.Text = "Checking for NKK Runtime updates…";
            var progress = new Progress<string>(message => UpdateStatusText.Text = message);
            var updatedPath = await _runtimeUpdateService.CheckAndInstallLatestAsync(
                _runtimePath, progress, CancellationToken.None);
            if (!string.IsNullOrWhiteSpace(updatedPath))
            {
                _runtimePath = updatedPath;
                UpdateRunButton();
                RefreshOverviewCards();
                RuntimePathText.Text = GetRuntimeDisplayName(updatedPath);
                UpdateStatusText.Text = "NKK Runtime updated safely. New version will be used for the next Android app launch.";
                AppLog.Info("NKK Runtime update installed side-by-side. Existing app data was preserved.");
            }
            else
            {
                UpdateStatusText.Text = "DroidBox and NKK Runtime update checks completed.";
            }
        }
        catch (Exception ex)
        {
            UpdateStatusText.Text = "NKK Runtime update check unavailable. Your installed runtime and app data are unchanged.";
            AppLog.Warning("NKK Runtime update check failed: " + ex.Message);
        }
        finally
        {
            _runtimeUpdateCheckRunning = false;
        }
    }

    private void SelectButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Select Android APK", Filter = "Android packages (*.apk;*.xapk;*.apkm;*.apks;*.aab)|*.apk;*.xapk;*.apkm;*.apks;*.aab|APK files (*.apk)|*.apk|Android bundles (*.xapk;*.apkm;*.apks;*.aab)|*.xapk;*.apkm;*.apks;*.aab|All files (*.*)|*.*", CheckFileExists = true };
        if (dialog.ShowDialog() == true) ShowSelected(dialog.FileName);
    }
    private void Window_DragOver(object sender, DragEventArgs e) => e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0) foreach (var file in files.Where(IsSupportedPackage)) ShowSelected(file);
    }
    private void ShowSelected(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || !IsSupportedPackage(info.FullName))
        {
            MessageBox.Show("Choose an APK, XAPK, APKM, APKS or AAB Android package.", "DroidBox", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            Directory.CreateDirectory(LibraryDirectory);
            var existing = _apps.FirstOrDefault(a => string.Equals(a.OriginalPath, info.FullName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(a.ApkPath, info.FullName, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                var safeName = Path.GetFileName(info.Name);
                var destination = Path.Combine(LibraryDirectory, safeName);
                if (File.Exists(destination)) destination = Path.Combine(LibraryDirectory, Path.GetFileNameWithoutExtension(safeName) + "-" + Guid.NewGuid().ToString("N")[..8] + Path.GetExtension(safeName));
                File.Copy(info.FullName, destination, overwrite: false);
                existing = new ApkLibraryEntry { Id = Guid.NewGuid().ToString("N"), DisplayName = Path.GetFileNameWithoutExtension(info.Name), ApkPath = destination, OriginalPath = info.FullName, PackageSummary = info.Extension.Equals(".apk", StringComparison.OrdinalIgnoreCase) ? "Reading app details…" : info.Extension.TrimStart('.').ToUpperInvariant() + " package" };
                _apps.Add(existing);
                SaveAppLibrary();
            }
            if (string.IsNullOrWhiteSpace(existing.IconPath) || !File.Exists(existing.IconPath))
            {
                existing.IconPath = ExtractPackageIcon(info.FullName, existing.Id);
                existing.Icon = LoadPackageIcon(existing.IconPath);
                SaveAppLibrary();
            }
            else
            {
                existing.Icon = LoadPackageIcon(existing.IconPath);
            }
            AppLibraryList.SelectedItem = existing;
            AppLibraryList.ScrollIntoView(existing);
            _selectedApkPath = existing.ApkPath;
            UpdateRunButton();
            FileInfoText.Text = $"{FormatSize(new FileInfo(existing.ApkPath).Length)} · Stored on this PC";
            SelectedAppTitle.Text = existing.DisplayName;
            InspectStatus.Text = info.Extension.Equals(".apk", StringComparison.OrdinalIgnoreCase)
                ? "Reading app details. The APK is not executed during inspection."
                : "Package added. Runtime support depends on the Android app and its required features.";
            MetadataText.Text = "";
            EmptyState.Visibility = _apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            AppCountText.Text = $"  ·  {_apps.Count} app{(_apps.Count == 1 ? "" : "s")}";

        }
        catch (Exception ex)
        {
            InspectStatus.Text = "Could not add this APK to your library: " + ex.Message;
        }
    }

    private void AppLibraryList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (AppLibraryList.SelectedItem is ApkLibraryEntry && RunAppButton.IsEnabled)
            RunAppButton_Click(sender, new RoutedEventArgs());
    }


    private void RefreshOverviewCards()
    {
        OverviewAppCount.Text = _apps.Count.ToString(CultureInfo.InvariantCulture);
        OverviewArchitecture.Text = RuntimeInformation.OSArchitecture.ToString();
        var runtimeReady = !string.IsNullOrWhiteSpace(_runtimePath) && File.Exists(_runtimePath);
        OverviewRuntime.Text = runtimeReady ? "Available" : "Not detected";
        SidebarRuntimeStatus.Text = runtimeReady ? "Runtime detected" : "Runtime not ready";
        EmptyState.Visibility = _apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AppCountText.Text = $"  ·  {_apps.Count} app{(_apps.Count == 1 ? "" : "s")}";
    }

    private void ShowLibraryButton_Click(object sender, RoutedEventArgs e)
    {
        AppLibraryList.ScrollIntoView(AppLibraryList.SelectedItem ?? (_apps.Count > 0 ? _apps[0] : null));
        InspectStatus.Text = $"Your library contains {_apps.Count} Android package(s).";
    }
    private void RefreshLibraryButton_Click(object sender, RoutedEventArgs e)
    {
        _appView?.Refresh();
        AppCountText.Text = $"  ·  {_apps.Count} app{(_apps.Count == 1 ? "" : "s")}";
        OverviewAppCount.Text = _apps.Count.ToString(CultureInfo.InvariantCulture);
        EmptyState.Visibility = _apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        InspectStatus.Text = "App library refreshed.";
    }
    private void OpenSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var about = new AboutWindow(_runtimePath) { Owner = this };
        about.ShowDialog();
    }

    private void DockHomeButton_Click(object sender, RoutedEventArgs e)
    {
        AppLibraryList.SelectedItem = null;
        _selectedApkPath = null;
        SelectedAppTitle.Text = "Welcome home";
        InspectStatus.Text = "Choose an app from your library or add a new Android package.";
        FileInfoText.Text = "";
        MetadataText.Text = "";
        UpdateRunButton();
    }
    private void DockAppButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button || button.Tag is not ApkLibraryEntry entry) return;
        AppLibraryList.SelectedItem = entry;
        if (RunAppButton.IsEnabled) RunAppButton_Click(sender, new RoutedEventArgs());
        else InspectStatus.Text = "This app is selected. The managed runtime is not ready in this build.";
    }
    private void AppLibraryList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (AppLibraryList.SelectedItem is not ApkLibraryEntry entry)
        {
            SelectedAppDetailsPanel.Visibility = Visibility.Collapsed;
            return;
        }
        SelectedAppDetailsPanel.Visibility = Visibility.Visible;
        SelectedAppTitle.Text = entry.DisplayName;
        _inspection?.Cancel();
        _inspection?.Dispose();
        _inspection = new CancellationTokenSource();
        _selectedApkPath = entry.ApkPath;
        UpdateRunButton();
        FileInfoText.Text = File.Exists(entry.ApkPath) ? $"{FormatSize(new FileInfo(entry.ApkPath).Length)} · Stored in DroidBox library" : "APK file is missing. Remove and add it again.";
        InspectStatus.Text = "Reading app details…";
        MetadataText.Text = "";
        if (File.Exists(entry.ApkPath) && Path.GetExtension(entry.ApkPath).Equals(".apk", StringComparison.OrdinalIgnoreCase))
            _ = InspectAsync(entry.ApkPath, _inspection.Token);
        else
            InspectStatus.Text = "Android bundle selected. DroidBox will pass it to the bundled runtime.";
    }

    private void RemoveAppButton_Click(object sender, RoutedEventArgs e)
    {
        if (AppLibraryList.SelectedItem is not ApkLibraryEntry entry) return;
        var answer = MessageBox.Show($"Remove {entry.DisplayName} from the DroidBox library? The original APK file on your PC will not be deleted.", "Remove app", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        _apps.Remove(entry);
        if (string.Equals(_selectedApkPath, entry.ApkPath, StringComparison.OrdinalIgnoreCase)) _selectedApkPath = null;
        try { if (File.Exists(entry.ApkPath)) File.Delete(entry.ApkPath); } catch { }
        SaveAppLibrary();
        FileInfoText.Text = "Select an app from your library, or add another APK.";
        InspectStatus.Text = "";
        MetadataText.Text = "";
        UpdateRunButton();
        EmptyState.Visibility = _apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        AppCountText.Text = $"  ·  {_apps.Count} app{(_apps.Count == 1 ? "" : "s")}";
    }

    private void LoadAppLibrary()
    {
        try
        {
            if (!File.Exists(LibraryIndexPath)) return;
            var saved = JsonSerializer.Deserialize<List<ApkLibraryEntry>>(File.ReadAllText(LibraryIndexPath)) ?? new();
            foreach (var entry in saved.Where(a => !string.IsNullOrWhiteSpace(a.ApkPath) && File.Exists(a.ApkPath) && IsSupportedPackage(a.ApkPath)))
            {
                entry.Icon = LoadPackageIcon(entry.IconPath);
                _apps.Add(entry);
            }
            EmptyState.Visibility = _apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            AppCountText.Text = $"  ·  {_apps.Count} app{(_apps.Count == 1 ? "" : "s")}";
        }
        catch
        {
            InspectStatus.Text = "Your saved app list could not be read. APK files have not been deleted.";
        }
    }

    private void SaveAppLibrary()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LibraryIndexPath)!);
            var temporary = LibraryIndexPath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(_apps.ToList(), new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, LibraryIndexPath, overwrite: true);
        }
        catch (Exception ex)
        {
            MessageBox.Show("DroidBox could not save the app library: " + ex.Message, "App library", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private sealed class ApkLibraryEntry
    {
        public string Id { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string PackageSummary { get; set; } = "";
        public string ApkPath { get; set; } = "";
        public string OriginalPath { get; set; } = "";
        public string? IconPath { get; set; }
        public string Glyph => string.IsNullOrWhiteSpace(DisplayName) ? "A" : DisplayName[..1].ToUpperInvariant();
        [JsonIgnore] public ImageSource? Icon { get; set; }
    }

    private static string? ExtractPackageIcon(string packagePath, string appId)
    {
        try
        {
            using var archive = ZipFile.OpenRead(packagePath);
            string? iconName = null;
            var manifest = archive.GetEntry("manifest.json");
            if (manifest is not null && manifest.Length <= 256 * 1024)
            {
                using var stream = manifest.Open();
                using var json = JsonDocument.Parse(stream);
                if (json.RootElement.TryGetProperty("icon", out var iconValue))
                    iconName = iconValue.GetString()?.Replace('\\', '/');
            }

            ZipArchiveEntry? iconEntry = null;
            if (!string.IsNullOrWhiteSpace(iconName) && !iconName.StartsWith('/') && !iconName.Split('/').Contains(".."))
                iconEntry = archive.GetEntry(iconName);

            if (iconEntry is null)
            {
                iconEntry = archive.Entries
                    .Where(e => e.Length > 0 && e.Length <= 2 * 1024 * 1024 &&
                        e.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) &&
                        (e.FullName.Contains("/mipmap-", StringComparison.OrdinalIgnoreCase) ||
                         e.FullName.Contains("/drawable-", StringComparison.OrdinalIgnoreCase) ||
                         Path.GetFileName(e.FullName).Equals("icon.png", StringComparison.OrdinalIgnoreCase)))
                    .OrderByDescending(e => e.FullName.Contains("xxxhdpi", StringComparison.OrdinalIgnoreCase))
                    .ThenByDescending(e => e.Length)
                    .FirstOrDefault();
            }
            if (iconEntry is null || iconEntry.Length <= 0 || iconEntry.Length > 2 * 1024 * 1024) return null;

            var iconDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroidBox", "Icons");
            Directory.CreateDirectory(iconDirectory);
            var destination = Path.Combine(iconDirectory, appId + ".png");
            using (var input = iconEntry.Open())
            using (var output = File.Create(destination))
                input.CopyTo(output);
            return destination;
        }
        catch { return null; }
    }

    private static ImageSource? LoadPackageIcon(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.DecodePixelWidth = 128;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch { return null; }
    }

    private async Task InspectAsync(string apkPath, CancellationToken cancellationToken)
    {
        Process? activeProcess = null;
        var root = FindInspectorRoot();
        if (root is null)
        {
            InspectStatus.Text = "Inspector files not found. Run from a DroidBox source checkout.";
            return;
        }
        try
        {
            var bundledPython = Path.Combine(AppContext.BaseDirectory, "python", "python.exe");
            var configuredPython = Environment.GetEnvironmentVariable("DROIDBOX_PYTHON");
            var python = !string.IsNullOrWhiteSpace(configuredPython) ? configuredPython
                : File.Exists(bundledPython) ? bundledPython
                : "python";
            var psi = new ProcessStartInfo(python)
            {
                WorkingDirectory = root,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            // Embedded Python runs in isolated mode; explicitly add the package root
            // so the bundled "scripts" package is importable regardless of the launch folder.
            psi.ArgumentList.Add("-c");
            psi.ArgumentList.Add("import runpy,sys; sys.path.insert(0, sys.argv.pop(1)); runpy.run_module('scripts.apk_inspector', run_name='__main__')");
            psi.ArgumentList.Add(root);
            psi.ArgumentList.Add("--skip-hash");
            psi.ArgumentList.Add(apkPath);
            activeProcess = new Process { StartInfo = psi };
            if (!activeProcess.Start()) { InspectStatus.Text = "Could not start the inspector."; return; }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            var stdoutTask = ReadBoundedAsync(activeProcess.StandardOutput, 2_000_000, timeout.Token);
            var stderrTask = ReadBoundedAsync(activeProcess.StandardError, 32_000, timeout.Token);
            await Task.WhenAll(stdoutTask, stderrTask, activeProcess.WaitForExitAsync(timeout.Token));
            var outputResult = await stdoutTask;
            var errorResult = await stderrTask;
            if (outputResult.truncated) { InspectStatus.Text = "Inspector output exceeded the safety limit."; return; }
            var output = outputResult.text;
            var error = errorResult.text;
            if (errorResult.truncated) error += "\n[stderr truncated]";
            if (activeProcess.ExitCode != 0) { InspectStatus.Text = "Inspection failed."; MetadataText.Text = error.Length > 1200 ? error[..1200] : error; return; }
            using var json = JsonDocument.Parse(output);
            var data = json.RootElement;
            string Read(string key) => data.TryGetProperty(key, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : "—";
            var package = Read("package");
            var appLabel = Read("application_label");
            var version = Read("version_name");
            var minSdk = Read("min_sdk");
            var targetSdk = Read("target_sdk");
            var permissions = data.TryGetProperty("permissions", out var p) && p.ValueKind == JsonValueKind.Array ? p.GetArrayLength() : 0;
            var activities = data.TryGetProperty("activities", out var a) && a.ValueKind == JsonValueKind.Array ? a.GetArrayLength() : 0;
            var dex = data.TryGetProperty("dex_files", out var d) && d.ValueKind == JsonValueKind.Array ? d.GetArrayLength() : 0;
            var libs = data.TryGetProperty("native_libraries", out var l) && l.ValueKind == JsonValueKind.Array ? l.GetArrayLength() : 0;
            if (AppLibraryList.SelectedItem is ApkLibraryEntry selectedEntry && string.Equals(selectedEntry.ApkPath, apkPath, StringComparison.OrdinalIgnoreCase))
            {
                selectedEntry.PackageSummary = package;
                if (appLabel != "—" && !appLabel.StartsWith("@", StringComparison.Ordinal))
                    selectedEntry.DisplayName = appLabel;
                SelectedAppTitle.Text = selectedEntry.DisplayName;
                _appView?.Refresh();
                SaveAppLibrary();
            }
            InspectStatus.Text = "App details loaded. Double-click its icon or choose Launch app.";
            MetadataText.Text = $"Package: {package}\nVersion: {version}\nSDK: min {minSdk} / target {targetSdk}\nPermissions: {permissions} • Activities: {activities}\nDEX files: {dex} • Native libraries: {libs}";
        }
        catch (OperationCanceledException)
        {
            try { if (activeProcess is { HasExited: false }) activeProcess.Kill(entireProcessTree: true); } catch { }
            InspectStatus.Text = "Inspection cancelled or timed out.";
        }
        catch (Exception ex)
        {
            InspectStatus.Text = "Inspector unavailable. Check Python installation.";
            MetadataText.Text = ex.Message.Length > 800 ? ex.Message[..800] : ex.Message;
        }
        finally { activeProcess?.Dispose(); }
    }
    private void DownloadRuntimeButton_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("https://github.com/flessan/stubuika/releases") { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Could not open runtime downloads", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void DownloadTestApkButton_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("https://github.com/nkrishnakarthik2007-hash/DroidBox/actions/workflows/build-smoke-test-apk.yml") { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Could not open test APK workflow", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void SelectRuntimeButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Select Android runtime component", Filter = "Runtime executable (*.exe)|*.exe", CheckFileExists = true };
        if (dialog.ShowDialog() != true) return;
        _runtimePath = dialog.FileName;
        _runtimeManaged = false;
        RuntimePathText.Text = GetRuntimeDisplayName(_runtimePath);
        UpdateRunButton();
        SaveRuntimeSettings();
    }
    private void ManageGoogleServicesButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_runtimePath) || !File.Exists(_runtimePath))
        {
            UpdateStatusText.Text = "The Android runtime is not available. Repair or update DroidBox first.";
            return;
        }
        try
        {
            var userDataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroidBox");
            var legacyDataRoot = Path.Combine(userDataRoot, "LunariaData");
            var dataRoot = Directory.Exists(legacyDataRoot)
                ? legacyDataRoot
                : Path.Combine(userDataRoot, "DroidBoxRuntimeData");
            var legacyConfig = Path.Combine(userDataRoot, "lunaria.conf");
            var runtimeConfig = File.Exists(legacyConfig)
                ? legacyConfig
                : Path.Combine(userDataRoot, "droidbox-runtime.conf");
            Directory.CreateDirectory(userDataRoot);
            Directory.CreateDirectory(dataRoot);
            if (!File.Exists(runtimeConfig))
                File.WriteAllText(runtimeConfig, "# NKK DroidBox runtime settings\n");

            var psi = new ProcessStartInfo(_runtimePath)
            {
                WorkingDirectory = Path.GetDirectoryName(_runtimePath) ?? AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = false
            };
            psi.ArgumentList.Add("--config");
            psi.ArgumentList.Add(runtimeConfig);
            psi.ArgumentList.Add("--google-services");
            psi.ArgumentList.Add("--data-root");
            psi.ArgumentList.Add(dataRoot);
            Process.Start(psi);
            UpdateStatusText.Text = "Google services manager opened. Use genuine Google-signed packages, then restart the Android app.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Could not open the Google services manager.", ex);
            UpdateStatusText.Text = "Could not open Google services manager: " + ex.Message;
        }
    }

    private async void CheckRuntimeButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_runtimePath) || !File.Exists(_runtimePath))
        {
            RuntimeDiagnosticsText.Text = "Select a runtime executable first.";
            return;
        }
        RuntimeDiagnosticsText.Text = "Checking runtime and Windows host…";
        Process? process = null;
        try
        {
            var psi = new ProcessStartInfo(_runtimePath) { WorkingDirectory = Path.GetDirectoryName(_runtimePath) ?? AppContext.BaseDirectory, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            psi.ArgumentList.Add("diagnostics");
            psi.ArgumentList.Add("--json");
            process = new Process { StartInfo = psi };
            if (!process.Start()) { RuntimeDiagnosticsText.Text = "Could not start runtime diagnostics."; return; }
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var stdout = ReadBoundedAsync(process.StandardOutput, 24_000, timeout.Token);
            var stderr = ReadBoundedAsync(process.StandardError, 8_000, timeout.Token);
            await Task.WhenAll(stdout, stderr, process.WaitForExitAsync(timeout.Token));
            var output = (await stdout).text;
            var error = (await stderr).text;
            if (process.ExitCode == 0)
            {
                RuntimeDiagnosticsText.Text = "Runtime diagnostics completed.\n" + (output.Length > 1800 ? output[..1800] : output);
            }
            else
            {
                var detail = string.IsNullOrWhiteSpace(error) ? output : error;
                RuntimeDiagnosticsText.Text = $"Diagnostics exited with code {process.ExitCode}.\n" + (detail.Length > 1400 ? detail[..1400] : detail);
            }
        }
        catch (OperationCanceledException)
        {
            try { if (process is { HasExited: false }) process.Kill(entireProcessTree: true); } catch { }
            RuntimeDiagnosticsText.Text = "Runtime diagnostics timed out after 12 seconds.";
        }
        catch (Exception ex) { RuntimeDiagnosticsText.Text = "Runtime diagnostics failed: " + (ex.Message.Length > 500 ? ex.Message[..500] : ex.Message); }
        finally { process?.Dispose(); }
    }
    private void RunAppButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedApkPath) || !File.Exists(_selectedApkPath))
        {
            MessageBox.Show("Select an Android package first.", "DroidBox", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (string.IsNullOrWhiteSpace(_runtimePath) || !File.Exists(_runtimePath))
        {
            MessageBox.Show("The Android runtime component is missing from this DroidBox build.", "DroidBox", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var warning = "Experimental Android runtime launch. DroidBox does not sandbox this package yet. The app may access files, network, and other resources available to your Windows account. Only run APKs you trust. Continue?";
        if (MessageBox.Show(warning, "Security warning", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            AppLog.Info($"Starting Android runtime for selected package. File exists={File.Exists(_selectedApkPath)}.");
            var psi = new ProcessStartInfo(_runtimePath)
            {
                WorkingDirectory = Path.GetDirectoryName(_runtimePath) ?? AppContext.BaseDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            if (_activeRuntimeProcess is { HasExited: false })
            {
                MessageBox.Show("A runtime session is already running. Stop it before launching another APK.", "DroidBox", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var userDataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroidBox");
            var legacyDataRoot = Path.Combine(userDataRoot, "LunariaData");
            var legacyCache = Path.Combine(userDataRoot, "LunariaCache");
            var legacyConfig = Path.Combine(userDataRoot, "lunaria.conf");
            // Reuse existing guest data from older DroidBox builds; never reset app data during an update.
            var dataRoot = Directory.Exists(legacyDataRoot) ? legacyDataRoot : Path.Combine(userDataRoot, "DroidBoxRuntimeData");
            var packageCache = Directory.Exists(legacyCache) ? legacyCache : Path.Combine(userDataRoot, "DroidBoxRuntimeCache");
            var runtimeConfig = File.Exists(legacyConfig) ? legacyConfig : Path.Combine(userDataRoot, "droidbox-runtime.conf");
            Directory.CreateDirectory(userDataRoot);
            Directory.CreateDirectory(dataRoot);
            Directory.CreateDirectory(packageCache);
            if (!File.Exists(runtimeConfig)) File.WriteAllText(runtimeConfig, "# DroidBox persistent runtime settings\n");
            psi.ArgumentList.Add("--config");
            psi.ArgumentList.Add(runtimeConfig);
            psi.ArgumentList.Add("--data-root");
            psi.ArgumentList.Add(dataRoot);
            psi.ArgumentList.Add(_selectedApkPath);
            psi.Environment["LUNARIA_CACHE_DIR"] = packageCache;
            var logDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroidBox", "Logs");
            Directory.CreateDirectory(logDirectory);
            var logPath = Path.Combine(logDirectory, $"runtime-{DateTime.Now:yyyyMMdd-HHmmss}.log");
            var logLock = new object();
            var missingGoogleServices = 0;
            var invalidGoogleSignature = 0;
            void WriteRuntimeLog(string source, string? line)
            {
                if (line is null) return;
                // Keep lightweight compatibility signals so the exit message can explain known missing services.
                if (line.Contains("com.android.vending", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("com.google.android.gms", StringComparison.OrdinalIgnoreCase))
                    System.Threading.Interlocked.Exchange(ref missingGoogleServices, 1);
                if (line.Contains("signature is invalid", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("GoogleSignatureVerifier", StringComparison.OrdinalIgnoreCase))
                    System.Threading.Interlocked.Exchange(ref invalidGoogleSignature, 1);
                try
                {
                    // Keep diagnostic logs bounded even if a runtime emits an unusually large line.
                    if (line.Length > 8_000) line = line[..8_000] + " [line truncated]";
                    lock (logLock)
                    {
                        var currentSize = File.Exists(logPath) ? new FileInfo(logPath).Length : 0;
                        if (currentSize >= 2 * 1024 * 1024) return;
                        var entry = $"[{DateTime.Now:O}] [{source}] {line}{Environment.NewLine}";
                        var remaining = (2 * 1024 * 1024) - currentSize;
                        if (entry.Length > remaining) entry = entry[..Math.Max(0, (int)remaining)];
                        if (entry.Length > 0) File.AppendAllText(logPath, entry);
                    }
                }
                catch { /* Logging must never prevent the runtime from running. */ }
            }
            // Ask Windows Error Reporting for small per-user dumps of this runtime only.
            // These contain crash stacks and module state, not a full-memory dump.
            try
            {
                var crashDumpDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroidBox", "CrashDumps");
                Directory.CreateDirectory(crashDumpDirectory);
                using var dumpKey = Registry.CurrentUser.CreateSubKey(
                    @"Software\Microsoft\Windows\Windows Error Reporting\LocalDumps\" + Path.GetFileName(_runtimePath),
                    writable: true);
                if (dumpKey is not null)
                {
                    dumpKey.SetValue("DumpFolder", crashDumpDirectory, RegistryValueKind.ExpandString);
                    dumpKey.SetValue("DumpType", 1, RegistryValueKind.DWord);
                    dumpKey.SetValue("DumpCount", 3, RegistryValueKind.DWord);
                    WriteRuntimeLog("droidbox", $"Windows crash-dump capture enabled for {Path.GetFileName(_runtimePath)} at {crashDumpDirectory}.");
                }
            }
            catch (Exception dumpException)
            {
                WriteRuntimeLog("droidbox", "Windows crash-dump capture could not be configured: " + dumpException.Message);
            }

            // Capacitor apps depend on Android WebView. On Windows, the runtime
            // hosts WebView through a Chromium-family browser using the DevTools pipe.
            // Prefer an installed Edge/Chrome binary when the user has not overridden it.
            psi.Environment.TryGetValue("LUNARIA_WEB_ENGINE", out var environmentWebEngine);
            psi.Environment.TryGetValue("LUNARIA_WEB_BROWSER", out var environmentWebBrowser);
            var configuredWebEngine = environmentWebEngine
                ?? ReadRuntimeConfigValue(runtimeConfig, "LUNARIA_WEB_ENGINE");
            var configuredWebBrowser = environmentWebBrowser
                ?? ReadRuntimeConfigValue(runtimeConfig, "LUNARIA_WEB_BROWSER");
            if (string.IsNullOrWhiteSpace(configuredWebBrowser)
                && (string.IsNullOrWhiteSpace(configuredWebEngine)
                    || configuredWebEngine.Equals("auto", StringComparison.OrdinalIgnoreCase)
                    || configuredWebEngine.Equals("chrome", StringComparison.OrdinalIgnoreCase)))
            {
                var webBrowser = FindChromiumBrowser();
                if (!string.IsNullOrWhiteSpace(webBrowser))
                {
                    psi.Environment["LUNARIA_WEB_ENGINE"] = "chrome";
                    psi.Environment["LUNARIA_WEB_BROWSER"] = webBrowser;
                    WriteRuntimeLog("droidbox", $"Using installed Chromium WebView host: {Path.GetFileName(webBrowser)}");
                }
                else
                {
                    WriteRuntimeLog("droidbox", "No Chrome/Chromium-family browser was found. Android apps that use WebView may show a blank or stuck screen.");
                }
            }

            var process = new Process { StartInfo = psi, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, args) => WriteRuntimeLog("stdout", args.Data);
            process.ErrorDataReceived += (_, args) => WriteRuntimeLog("stderr", args.Data);
            process.Exited += (_, _) => Dispatcher.BeginInvoke(() =>
            {
                if (!ReferenceEquals(_activeRuntimeProcess, process)) return;
                var exitCode = process.ExitCode;
                WriteRuntimeLog("droidbox", $"Runtime exited with code {exitCode}.");
                _activeRuntimeProcess = null;
                StopRuntimeButton.IsEnabled = false;
                UpdateRunButton();
                var googleServicesMissing = System.Threading.Volatile.Read(ref missingGoogleServices) == 1;
                var isAccessViolation = exitCode == unchecked((int)0xC0000005);
                var failureSummary = isAccessViolation
                    ? "The Android runtime hit a native memory-access crash (0xC0000005). Windows stopped the runtime after it reached the app's native/graphics execution stage."
                    : $"The Android runtime stopped with exit code {exitCode} (0x{unchecked((uint)exitCode):X8}).";
                if (googleServicesMissing)
                    failureSummary += " The log also shows Google Play services / Play Store binding requests that this runtime could not satisfy; this may affect apps that depend on Google services, but the log does not prove it caused the native crash.";
                if (System.Threading.Volatile.Read(ref invalidGoogleSignature) == 1)
                    failureSummary += " The installed Google Play services package also failed Google's signature check. Repacked or unofficial GMS APKs are not valid substitutes; this is a separate compatibility issue from the native crash.";
                InspectStatus.Text = exitCode == 0
                    ? $"Runtime process ended normally, but app rendering is not confirmed. Log: {logPath}"
                    : $"{failureSummary} Log: {logPath}";
                if (exitCode != 0)
                {
                    var answer = MessageBox.Show(
                        $"{failureSummary}\n\nDroidBox saved the diagnostic log here:\n{logPath}\n\nOpen Diagnostics now?",
                        "NKK DroidBox · Runtime stopped", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (answer == MessageBoxResult.Yes) OpenRuntimeLogsButton_Click(this, new RoutedEventArgs());
                }
                process.Dispose();
            });
            if (!process.Start())
            {
                process.Dispose();
                AppLog.Error("Windows Process.Start returned false for the Android runtime.");
                InspectStatus.Text = "Windows could not start the Android runtime.";
                return;
            }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            _activeRuntimeProcess = process;
            StopRuntimeButton.IsEnabled = true;
            RunAppButton.IsEnabled = false;
            WriteRuntimeLog("droidbox", $"Started PID {process.Id}; APK: {_selectedApkPath}");
            AppLog.Info($"Android runtime process started. PID={process.Id}; log={logPath}");
            InspectStatus.Text = $"Runtime started (PID {process.Id}). Log: {logPath}. This does not confirm successful APK rendering.";
        }
        catch (Exception ex)
        {
            AppLog.Error("Android runtime launch failed before the process was fully started.", ex);
            InspectStatus.Text = "Android runtime launch failed.";
            MessageBox.Show(ex.Message, "DroidBox", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
    private void OpenRuntimeLogsButton_Click(object sender, RoutedEventArgs e)
    {
        var diagnostics = new DiagnosticsWindow { Owner = this };
        diagnostics.ShowDialog();
    }
    private void StopRuntimeButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_activeRuntimeProcess is { HasExited: false } process)
            {
                process.Kill(entireProcessTree: true);
                InspectStatus.Text = "Stop requested for the runtime process.";
            }
            else
            {
                StopRuntimeButton.IsEnabled = false;
                UpdateRunButton();
            }
        }
        catch (Exception ex)
        {
            InspectStatus.Text = "Could not stop runtime process.";
            MessageBox.Show(ex.Message, "DroidBox", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
    private static bool IsSupportedPackage(string path)
    {
        var extension = Path.GetExtension(path);
        return new[] { ".apk", ".xapk", ".apkm", ".apks", ".aab" }.Contains(extension, StringComparer.OrdinalIgnoreCase);
    }
    private void UpdateRunButton()
    {
        RunAppButton.IsEnabled = !string.IsNullOrWhiteSpace(_selectedApkPath)
            && File.Exists(_selectedApkPath)
            && IsSupportedPackage(_selectedApkPath)
            && !string.IsNullOrWhiteSpace(_runtimePath)
            && File.Exists(_runtimePath)
            && !(_activeRuntimeProcess is { HasExited: false });
    }
    private static string GetRuntimeDisplayName(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return "NKK DroidBox Runtime · not detected";
        try
        {
            var version = FileVersionInfo.GetVersionInfo(path).FileVersion;
            return string.IsNullOrWhiteSpace(version)
                ? "NKK DroidBox Runtime · experimental"
                : $"NKK DroidBox Runtime · {version}";
        }
        catch
        {
            return "NKK DroidBox Runtime · version unavailable";
        }
    }

    private static string? ReadRuntimeConfigValue(string configPath, string key)
    {
        try
        {
            if (!File.Exists(configPath)) return null;
            foreach (var rawLine in File.ReadLines(configPath))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                var separator = line.IndexOf('=');
                if (separator <= 0 || !line[..separator].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
                return line[(separator + 1)..].Trim().Trim('"');
            }
        }
        catch { /* A bad config must not block APK startup. */ }
        return null;
    }

    private static string? FindChromiumBrowser()
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        }.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase);

        var relativePaths = new[]
        {
            Path.Combine("Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine("Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine("Chromium", "Application", "chrome.exe"),
            Path.Combine("Chromium", "chrome.exe")
        };

        foreach (var root in roots)
        {
            foreach (var relativePath in relativePaths)
            {
                var candidate = Path.Combine(root, relativePath);
                if (File.Exists(candidate)) return candidate;
            }
        }

        // Also check App Paths registrations for non-standard install locations.
        foreach (var executable in new[] { "msedge.exe", "chrome.exe", "chromium.exe" })
        {
            foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                try
                {
                    using var key = hive.OpenSubKey(
                        @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + executable);
                    var registeredPath = key?.GetValue(null) as string;
                    if (!string.IsNullOrWhiteSpace(registeredPath) && File.Exists(registeredPath))
                        return registeredPath;
                }
                catch { /* Continue with the next registered browser. */ }
            }
        }
        return null;
    }

    private void LoadRuntimeSettings()
    {
        try
        {
            // Prefer the runtime shipped with this app version. This also migrates
            // installations that previously saved a path to an older Stubuika build.
            var managedRuntime = _runtimeUpdateService.GetCurrentInstalledRuntime();
            if (!string.IsNullOrWhiteSpace(managedRuntime))
            {
                _runtimePath = managedRuntime;
                _runtimeManaged = true;
            }
            var bundledRoot = Path.Combine(AppContext.BaseDirectory, "runtime", "NKKRuntime");
            if (string.IsNullOrWhiteSpace(_runtimePath) && Directory.Exists(bundledRoot))
            {
                // The package folder carries NKK branding; the executable keeps its
                // upstream filename so the existing runtime and update pipeline remain compatible.
                _runtimePath = Directory.EnumerateFiles(bundledRoot, "lunaria.exe", SearchOption.AllDirectories).FirstOrDefault();
                _runtimeManaged = !string.IsNullOrWhiteSpace(_runtimePath);
            }
            // Backward-compatible fallback for older preview builds.
            if (string.IsNullOrWhiteSpace(_runtimePath))
            {
                var previousRuntimeRoot = Path.Combine(AppContext.BaseDirectory, "runtime", "Lunaria");
                if (Directory.Exists(previousRuntimeRoot))
                {
                    _runtimePath = Directory.EnumerateFiles(previousRuntimeRoot, "lunaria.exe", SearchOption.AllDirectories).FirstOrDefault();
                    _runtimeManaged = !string.IsNullOrWhiteSpace(_runtimePath);
                }
            }
            if (string.IsNullOrWhiteSpace(_runtimePath) && File.Exists(SettingsPath))
            {
                var settings = JsonSerializer.Deserialize<RuntimeSettings>(File.ReadAllText(SettingsPath));
                if (!string.IsNullOrWhiteSpace(settings?.RuntimePath) && File.Exists(settings.RuntimePath))
                    _runtimePath = settings.RuntimePath;
            }
            if (string.IsNullOrWhiteSpace(_runtimePath) || !File.Exists(_runtimePath))
            {
                var legacyRoot = Path.Combine(AppContext.BaseDirectory, "runtime", "Stubuika");
                if (Directory.Exists(legacyRoot))
                    _runtimePath = Directory.EnumerateFiles(legacyRoot, "stubuika.exe", SearchOption.AllDirectories).FirstOrDefault();
            }
            RuntimePathText.Text = !string.IsNullOrWhiteSpace(_runtimePath) && File.Exists(_runtimePath)
                ? GetRuntimeDisplayName(_runtimePath)
                : "NKK DroidBox Runtime is missing from this build.";
            UpdateRunButton();
        }
        catch { RuntimePathText.Text = "Could not locate the NKK DroidBox Runtime package."; }
    }
    private void SaveRuntimeSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new RuntimeSettings { RuntimePath = _runtimePath }));
        }
        catch (Exception ex)
        {
            MessageBox.Show("Runtime selected, but settings could not be saved: " + ex.Message, "DroidBox", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
    private sealed class RuntimeSettings { public string? RuntimePath { get; set; } }
    // Drain process pipes to avoid deadlocks, but retain only a small bounded amount of text.
    private static async Task<(string text, bool truncated)> ReadBoundedAsync(StreamReader reader, int maxChars, CancellationToken token)
    {
        var buffer = new char[4096];
        var retained = new StringBuilder(Math.Min(maxChars, 4096));
        var truncated = false;
        while (true)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(), token);
            if (read == 0) break;
            var remaining = maxChars - retained.Length;
            if (remaining > 0) retained.Append(buffer, 0, Math.Min(read, remaining));
            if (read > remaining) truncated = true;
        }
        return (retained.ToString(), truncated);
    }
    private static string? FindInspectorRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "scripts", "apk_inspector.py"))) return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }
    private static string FormatSize(long size) => size switch
    {
        < 1024 => $"{size} B",
        < 1024 * 1024 => $"{size / 1024.0:0.0} KB",
        _ => $"{size / 1024.0 / 1024:0.00} MB"
    };
}
