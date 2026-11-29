using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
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
    private void CopyDetails_Click(object sender, RoutedEventArgs e)
    {
        var details = new StringBuilder()
            .AppendLine("NKK DroidBox diagnostics")
            .AppendLine($"App version: {AppVersionText.Text}")
            .AppendLine($"Build ID: {BuildText.Text}")
            .AppendLine($"Runtime: {RuntimeText.Text}")
            .AppendLine($"Windows: {WindowsText.Text}")
            .AppendLine($"Architecture: {ArchitectureText.Text}")
            .AppendLine($"Install location: {InstallText.Text}")
            .ToString();
        try { Clipboard.SetText(details); MessageBox.Show("Version and system details copied. Paste them into your ChatGPT conversation.", "DroidBox", MessageBoxButton.OK, MessageBoxImage.Information); }
        catch (Exception ex) { MessageBox.Show("Could not copy details: " + ex.Message, "DroidBox", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}