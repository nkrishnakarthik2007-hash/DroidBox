using System.Diagnostics;
using System.IO;
using System.Windows;

namespace DroidBox.Windows;

public partial class SettingsWindow : Window
{
    private readonly string? _runtimePath;
    private readonly string _dataRoot;
    private readonly string _cacheRoot;
    private readonly string _configPath;

    public SettingsWindow(string? runtimePath)
    {
        InitializeComponent();
        _runtimePath = runtimePath;

        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroidBox");
        var legacyData = Path.Combine(root, "LunariaData");
        var legacyCache = Path.Combine(root, "LunariaCache");
        var legacyConfig = Path.Combine(root, "lunaria.conf");

        // Reuse the old folders when present so an update never strands existing app data.
        _dataRoot = Directory.Exists(legacyData) ? legacyData : Path.Combine(root, "DroidBoxRuntimeData");
        _cacheRoot = Directory.Exists(legacyCache) ? legacyCache : Path.Combine(root, "DroidBoxRuntimeCache");
        _configPath = File.Exists(legacyConfig) ? legacyConfig : Path.Combine(root, "droidbox-runtime.conf");

        RuntimePathText.Text = !string.IsNullOrWhiteSpace(_runtimePath) && File.Exists(_runtimePath)
            ? _runtimePath
            : "Runtime executable is not currently detected.";
        DataRootText.Text = _dataRoot;
        CacheRootText.Text = _cacheRoot;
        ConfigPathText.Text = _configPath;
    }

    private static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private void OpenRuntimeFolder_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_runtimePath) || !File.Exists(_runtimePath))
        {
            MessageBox.Show("The runtime folder is not available in this build.", "DroidBox Settings", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try { OpenFolder(Path.GetDirectoryName(_runtimePath)!); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "DroidBox Settings", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        try { OpenFolder(_dataRoot); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "DroidBox Settings", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void OpenCacheFolder_Click(object sender, RoutedEventArgs e)
    {
        try { OpenFolder(_cacheRoot); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "DroidBox Settings", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void OpenConfig_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_configPath)!);
            if (!File.Exists(_configPath))
                File.WriteAllText(_configPath, "# DroidBox runtime settings. Advanced options are read by Lunaria." + Environment.NewLine);
            var psi = new ProcessStartInfo("notepad.exe") { UseShellExecute = false };
            psi.ArgumentList.Add(_configPath);
            Process.Start(psi);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "DroidBox Settings", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}