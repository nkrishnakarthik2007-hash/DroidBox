using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace DroidBox.Windows;

public partial class SettingsWindow : Window
{
    private readonly Action<string?> _onRuntimeChanged;
    private readonly Action _openDiagnostics;
    private string? _selectedRuntimePath;

    public SettingsWindow(string? runtimePath, string dataFolder, Action<string?> onRuntimeChanged, Action openDiagnostics, Action checkUpdates)
    {
        InitializeComponent();
        _selectedRuntimePath = runtimePath;
        _onRuntimeChanged = onRuntimeChanged;
        _openDiagnostics = openDiagnostics;
        _checkUpdates = checkUpdates;
        DataFolderText.Text = dataFolder;
        RefreshRuntimeDisplay();
    }

    private void RefreshRuntimeDisplay()
    {
        RuntimePathText.Text = string.IsNullOrWhiteSpace(_selectedRuntimePath)
            ? "Bundled runtime (automatic detection)"
            : _selectedRuntimePath;
    }

    private void ChooseRuntimeButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Android runtime component",
            Filter = "Runtime executable (*.exe)|*.exe",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;
        _selectedRuntimePath = dialog.FileName;
        RuntimeStatusText.Text = "Custom runtime selected. Save settings to apply it.";
        RefreshRuntimeDisplay();
    }

    private void UseBundledRuntimeButton_Click(object sender, RoutedEventArgs e)
    {
        _selectedRuntimePath = null;
        RuntimeStatusText.Text = "DroidBox will automatically detect its bundled runtime when you save.";
        RefreshRuntimeDisplay();
    }

    private void OpenDataFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(DataFolderText.Text);
            var explorer = new ProcessStartInfo("explorer.exe") { UseShellExecute = true };
            explorer.ArgumentList.Add(DataFolderText.Text);
            Process.Start(explorer);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not open the DroidBox data folder: " + ex.Message, "DroidBox Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void CheckUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        RuntimeStatusText.Text = "Update check started. See the main launcher for its result.";
        _checkUpdates();
    }

    private readonly Action _checkUpdates;
    private void OpenDiagnosticsButton_Click(object sender, RoutedEventArgs e) => _openDiagnostics();

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(_selectedRuntimePath) && !File.Exists(_selectedRuntimePath))
        {
            MessageBox.Show("The selected runtime executable no longer exists. Choose another file or use the bundled runtime.", "DroidBox Settings", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _onRuntimeChanged(_selectedRuntimePath);
        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}