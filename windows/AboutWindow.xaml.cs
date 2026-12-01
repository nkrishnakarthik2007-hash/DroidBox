using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
namespace DroidBox.Windows;
public partial class AboutWindow : Window
{
    private readonly string? _runtimePath;
    public AboutWindow(string? runtimePath)
    {
        InitializeComponent();
        _runtimePath = runtimePath;
        var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var version = assembly.GetName().Version?.ToString() ?? "Unknown";
        AppVersionText.Text = string.IsNullOrWhiteSpace(info) ? version : info.Split('+')[0];
        BuildText.Text = assembly.ManifestModule.ModuleVersionId.ToString("D");
        RuntimeText.Text = GetRuntimeVersion(_runtimePath);
        AndroidPlatformText.Text = GetAndroidPlatform(_runtimePath);
        WindowsText.Text = $"{RuntimeInformation.OSDescription} (build {Environment.OSVersion.Version.Build})";
        ArchitectureText.Text = $"{RuntimeInformation.OSArchitecture} · {RuntimeInformation.ProcessArchitecture}";
        InstallText.Text = AppContext.BaseDirectory;
    }
    private static string GetRuntimeVersion(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "Not bundled / not detected";
        try
        {
            var v = FileVersionInfo.GetVersionInfo(path);
            return $"{Path.GetFileName(path)} · {(!string.IsNullOrWhiteSpace(v.FileVersion) ? v.FileVersion : "version not set")}";
        }
        catch { return Path.GetFileName(path) + " · version unavailable"; }
    }
    private static string GetAndroidPlatform(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "Not detected";
        try
        {
            var metadataPath = Path.Combine(Path.GetDirectoryName(path)!, "runtime-info.json");
            if (!File.Exists(metadataPath)) return "Platform metadata unavailable";
            using var document = JsonDocument.Parse(File.ReadAllText(metadataPath));
            var root = document.RootElement;
            var release = root.TryGetProperty("androidRelease", out var releaseValue) ? releaseValue.GetString() : null;
            var api = root.TryGetProperty("androidApiLevel", out var apiValue) ? apiValue.GetInt32().ToString() : null;
            var status = root.TryGetProperty("supportStatus", out var statusValue) ? statusValue.GetString() : null;
            if (string.IsNullOrWhiteSpace(release) || string.IsNullOrWhiteSpace(api)) return "Platform metadata incomplete";
            return $"{release} · API {api} · {status ?? "experimental"}";
        }
        catch { return "Platform metadata unreadable"; }
    }
    private void CopyDetails_Click(object sender, RoutedEventArgs e)
    {
        var details = new StringBuilder()
            .AppendLine("NKK DroidBox diagnostics")
            .AppendLine($"App version: {AppVersionText.Text}")
            .AppendLine($"Build ID: {BuildText.Text}")
            .AppendLine($"Runtime: {RuntimeText.Text}")
            .AppendLine($"Android platform: {AndroidPlatformText.Text}")
            .AppendLine($"Windows: {WindowsText.Text}")
            .AppendLine($"Architecture: {ArchitectureText.Text}")
            .AppendLine($"Install location: {InstallText.Text}")
            .ToString();
        try { Clipboard.SetText(details); MessageBox.Show("Version and system details copied. Paste them into your ChatGPT conversation.", "DroidBox", MessageBoxButton.OK, MessageBoxImage.Information); }
        catch (Exception ex) { MessageBox.Show("Could not copy details: " + ex.Message, "DroidBox", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}