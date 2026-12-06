using System.Windows;
using DroidBox.Windows.Cloud;

namespace DroidBox.Windows;

public partial class CloudAccountWindow : Window
{
    private readonly DroidBoxCloudClient _cloud = new();
    private CancellationTokenSource? _signInCancellation;

    public CloudAccountWindow()
    {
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
                return;
            }

            AccountText.Text = email;
            DeviceText.Text = $"{Environment.MachineName} · Registration not checked";
            RegisterButton.IsEnabled = true;
            SignOutButton.IsEnabled = true;
            SignInButton.IsEnabled = false;
            StatusText.Text = "Your DroidBox account is connected on this PC.";
        }
        catch (Exception ex)
        {
            AccountText.Text = "Could not verify account";
            StatusText.Text = ex.Message;
            RegisterButton.IsEnabled = false;
            SignOutButton.IsEnabled = false;
            SignInButton.IsEnabled = true;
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
