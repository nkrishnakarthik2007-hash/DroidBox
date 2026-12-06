using System.Windows;
using DroidBox.Windows.Cloud;

namespace DroidBox.Windows;

public partial class CloudAccountWindow : Window
{
    private readonly DroidBoxCloudClient _cloud = new();
    private readonly IReadOnlyCollection<CloudAppMetadata> _localApps;
    private CancellationTokenSource? _signInCancellation;

    public CloudAccountWindow(IReadOnlyCollection<CloudAppMetadata>? localApps = null)
    {
        _localApps = localApps ?? Array.Empty<CloudAppMetadata>();
        InitializeComponent();
        Loaded += async (_, _) => await RefreshAccountStatusAsync();
        Closing += (_, _) => _signInCancellation?.Cancel();
    }

    private async Task RefreshAccountStatusAsync()
    {
        try
        {
            var email = await _cloud.GetSignedInEmailAsync();
            if (string.IsNullOrWhiteSpace(email))
            {
                AccountText.Text = "Not connected";
                DeviceText.Text = $"{Environment.MachineName} · Not registered";
                RegisterButton.IsEnabled = false;
                SignOutButton.IsEnabled = false;
                SignInButton.IsEnabled = true;
                AppSyncCheckBox.IsEnabled = false;
                AppSyncCheckBox.IsChecked = false;
                SaveSyncButton.IsEnabled = false;
                SyncNowButton.IsEnabled = false;
                SyncSummaryText.Text = "Sign in to configure optional app metadata sync.";
                return;
            }

            AccountText.Text = email;
            DeviceText.Text = $"{Environment.MachineName} · Registration not checked";
            RegisterButton.IsEnabled = true;
            SignOutButton.IsEnabled = true;
            SignInButton.IsEnabled = false;
            AppSyncCheckBox.IsEnabled = true;
            var syncEnabled = await _cloud.GetAppMetadataSyncEnabledAsync();
            AppSyncCheckBox.IsChecked = syncEnabled;
            SaveSyncButton.IsEnabled = true;
            SyncNowButton.IsEnabled = syncEnabled && _localApps.Count > 0;
            SyncSummaryText.Text = _localApps.Count == 0
                ? "No inspected app metadata is ready. Select apps in your local library first."
                : $"{_localApps.Count} inspected app record(s) ready. Only names, package IDs and versions are shared.";
            StatusText.Text = "Your DroidBox account is connected on this PC.";
        }
        catch (Exception ex)
        {
            AccountText.Text = "Could not verify account";
            StatusText.Text = ex.Message;
            RegisterButton.IsEnabled = false;
            SignOutButton.IsEnabled = false;
            SignInButton.IsEnabled = true;
            AppSyncCheckBox.IsEnabled = false;
            SaveSyncButton.IsEnabled = false;
            SyncNowButton.IsEnabled = false;
        }
    }

    private async void SignInButton_Click(object sender, RoutedEventArgs e)
    {
        if (_signInCancellation is not null)
            return;

        SignInButton.IsEnabled = false;
        CancelButton.Visibility = Visibility.Visible;
        _signInCancellation = new CancellationTokenSource();
        try
        {
            StatusText.Text = "Starting secure sign-in…";
            var email = await _cloud.SignInWithMagicLinkAsync(
                EmailBox.Text,
                message => Dispatcher.Invoke(() => StatusText.Text = message),
                _signInCancellation.Token);

            AccountText.Text = email;
            StatusText.Text = "Account connected. Registering this Windows installation…";
            await _cloud.RegisterCurrentDeviceAsync(_signInCancellation.Token);
            DeviceText.Text = $"{Environment.MachineName} · Registered";
            await RefreshAccountStatusAsync();
            DeviceText.Text = $"{Environment.MachineName} · Registered";
            StatusText.Text = "DroidBox is connected and this PC is registered.";
        }
        catch (OperationCanceledException)
        {
            StatusText.Text = "Sign-in cancelled. You can try again whenever you're ready.";
            SignInButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            await RefreshAccountStatusAsync();
            StatusText.Text = ex.Message;
            SignInButton.IsEnabled = string.IsNullOrWhiteSpace(AccountText.Text) ||
                                     AccountText.Text == "Not connected" ||
                                     AccountText.Text == "Could not verify account";
        }
        finally
        {
            _signInCancellation.Dispose();
            _signInCancellation = null;
            CancelButton.Visibility = Visibility.Collapsed;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) =>
        _signInCancellation?.Cancel();

    private async void RegisterButton_Click(object sender, RoutedEventArgs e)
    {
        RegisterButton.IsEnabled = false;
        try
        {
            StatusText.Text = "Registering this Windows installation…";
            await _cloud.RegisterCurrentDeviceAsync();
            DeviceText.Text = $"{Environment.MachineName} · Registered";
            RegisterButton.IsEnabled = true;
            StatusText.Text = "This PC is registered to your DroidBox account.";
        }
        catch (Exception ex)
        {
            await RefreshAccountStatusAsync();
            StatusText.Text = ex.Message;
        }
    }


    private void AppSyncCheckBox_Click(object sender, RoutedEventArgs e)
    {
        SyncNowButton.IsEnabled = false;
        SyncStatusText.Text = "Save this setting before syncing.";
    }

    private async void SaveSyncButton_Click(object sender, RoutedEventArgs e)
    {
        SaveSyncButton.IsEnabled = false;
        try
        {
            var enabled = AppSyncCheckBox.IsChecked == true;
            await _cloud.SetAppMetadataSyncEnabledAsync(enabled);
            SyncNowButton.IsEnabled = enabled && _localApps.Count > 0;
            SyncStatusText.Text = enabled
                ? "Preference saved. Nothing has been uploaded yet; choose Sync now when you're ready."
                : "App metadata sync is off. Existing cloud records are not deleted.";
        }
        catch (Exception ex)
        {
            SyncStatusText.Text = ex.Message;
        }
        finally
        {
            SaveSyncButton.IsEnabled = true;
        }
    }

    private async void SyncNowButton_Click(object sender, RoutedEventArgs e)
    {
        if (AppSyncCheckBox.IsChecked != true)
        {
            SyncStatusText.Text = "Enable and save app metadata sync before uploading.";
            SyncNowButton.IsEnabled = false;
            return;
        }

        SyncNowButton.IsEnabled = false;
        try
        {
            SyncStatusText.Text = "Registering this PC and syncing app metadata…";
            var count = await _cloud.SyncAppLibraryMetadataAsync(_localApps);
            SyncStatusText.Text = $"Synced metadata for {count} app(s). APK files, file paths and Android app data were not uploaded.";
        }
        catch (Exception ex)
        {
            SyncStatusText.Text = ex.Message;
        }
        finally
        {
            SyncNowButton.IsEnabled = AppSyncCheckBox.IsChecked == true && _localApps.Count > 0;
        }
    }

    private async void SignOutButton_Click(object sender, RoutedEventArgs e)
    {
        SignOutButton.IsEnabled = false;
        try
        {
            await _cloud.SignOutAsync();
            EmailBox.Clear();
            await RefreshAccountStatusAsync();
            StatusText.Text = "Signed out on this PC. Local apps and data are unchanged.";
        }
        catch (Exception ex)
        {
            StatusText.Text = ex.Message;
            SignOutButton.IsEnabled = true;
        }
    }
}
