using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.Http;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Nodes;

namespace DroidBox.Windows.Cloud;

/// <summary>
/// Minimal desktop client for the NKK DroidBox cloud development project.
/// Only the publishable key is embedded; no server-side secret is shipped.
/// </summary>
public sealed record CloudAppMetadata(
    string PackageName,
    string DisplayName,
    string? VersionName,
    long? VersionCode);

public sealed class DroidBoxCloudClient
{
    public const string ProjectUrl = "https://tidusbmdistrensvszep.supabase.co";
    public const string PublishableKey = "sb_publishable_RVJdvbHNTugV6iUnMgS10g_AMd5zXCH";
    public const int CallbackPort = 43761;
    public const string CallbackPath = "/auth/callback/";
    public static string RedirectUri => $"http://127.0.0.1:{CallbackPort}{CallbackPath}";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("NKK.DroidBox.Cloud.Session.v1");
    private static readonly string StatePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DroidBox", "cloud-session.bin");

    private sealed class PersistedState
    {
        public string? AccessToken { get; set; }
        public string? RefreshToken { get; set; }
        public long ExpiresAtUnix { get; set; }
        public string? UserId { get; set; }
        public string? Email { get; set; }
        public string? DeviceId { get; set; }
        public string DeviceKey { get; set; } = "";
    }

    private sealed class AuthResponse
    {
        [JsonPropertyName("access_token")] public string? AccessToken { get; set; }
        [JsonPropertyName("refresh_token")] public string? RefreshToken { get; set; }
        [JsonPropertyName("expires_in")] public long ExpiresIn { get; set; }
        [JsonPropertyName("user")] public AuthUser? User { get; set; }
    }

    private sealed class AuthUser
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("email")] public string? Email { get; set; }
    }

    private sealed class DeviceRegistrationResponse
    {
        [JsonPropertyName("device")] public RegisteredDevice? Device { get; set; }
    }

    private sealed class RegisteredDevice
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
    }

    public async Task<string> SignInWithMagicLinkAsync(
        string email,
        Action<string>? status,
        CancellationToken cancellationToken)
    {
        email = email.Trim();
        if (email.Length is < 5 or > 254 || !email.Contains('@'))
            throw new ArgumentException("Enter a valid email address.", nameof(email));

        using var listener = new TcpListener(IPAddress.Loopback, CallbackPort);
        listener.Start(4);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));

        var verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url(SHA256.HashData(Encoding.UTF8.GetBytes(verifier)));
        // The PKCE verifier binds the returned authorization code to this desktop sign-in attempt.
        // Do not put a random state query parameter on redirect_to: Supabase redirect allow-lists
        // must match the configured callback URI, and the PKCE verifier already prevents code injection.
        var endpoint = $"{ProjectUrl}/auth/v1/otp?redirect_to={Uri.EscapeDataString(RedirectUri)}";
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.TryAddWithoutValidation("apikey", PublishableKey);
        request.Content = JsonContent.Create(new
        {
            email,
            create_user = true,
            code_challenge = challenge,
            code_challenge_method = "s256"
        }, options: JsonOptions);

        using var response = await Http.SendAsync(request, timeout.Token);
        await EnsureSuccessAsync(response, timeout.Token);

        status?.Invoke("Magic link sent. Open it on this Windows PC; waiting for the secure callback…");
        var authCode = await WaitForAuthCodeAsync(listener, timeout.Token);

        using var exchange = new HttpRequestMessage(
            HttpMethod.Post, $"{ProjectUrl}/auth/v1/token?grant_type=pkce");
        exchange.Headers.TryAddWithoutValidation("apikey", PublishableKey);
        exchange.Content = JsonContent.Create(new
        {
            auth_code = authCode,
            code_verifier = verifier
        }, options: JsonOptions);

        using var tokenResponse = await Http.SendAsync(exchange, timeout.Token);
        var token = await ReadSuccessAsync<AuthResponse>(tokenResponse, timeout.Token);
        if (string.IsNullOrWhiteSpace(token.AccessToken) ||
            string.IsNullOrWhiteSpace(token.RefreshToken) ||
            string.IsNullOrWhiteSpace(token.User?.Id))
            throw new InvalidOperationException("Supabase returned an incomplete sign-in session.");

        var saved = LoadState();
        if (!string.Equals(saved.UserId, token.User.Id, StringComparison.OrdinalIgnoreCase))
            saved.DeviceId = null;
        saved.AccessToken = token.AccessToken;
        saved.RefreshToken = token.RefreshToken;
        saved.ExpiresAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + Math.Max(60, token.ExpiresIn);
        saved.UserId = token.User.Id;
        saved.Email = token.User.Email ?? email;
        SaveState(saved);
        return saved.Email ?? email;
    }

    public async Task<string?> GetSignedInEmailAsync(CancellationToken cancellationToken = default)
    {
        var state = LoadState();
        if (string.IsNullOrWhiteSpace(state.RefreshToken))
            return null;

        await EnsureFreshSessionAsync(state, cancellationToken);
        if (string.IsNullOrWhiteSpace(state.AccessToken))
            return null;

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{ProjectUrl}/auth/v1/user");
        AddAuthHeaders(request, state.AccessToken);
        using var response = await Http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            ClearSession(state);
            SaveState(state);
            return null;
        }

        var user = await response.Content.ReadFromJsonAsync<AuthUser>(JsonOptions, cancellationToken);
        if (user is null || string.IsNullOrWhiteSpace(user.Id))
            return null;

        state.UserId = user.Id;
        state.Email = user.Email ?? state.Email;
        SaveState(state);
        return state.Email;
    }

    public async Task<string> RegisterCurrentDeviceAsync(CancellationToken cancellationToken = default)
    {
        var state = LoadState();
        await EnsureFreshSessionAsync(state, cancellationToken);
        if (string.IsNullOrWhiteSpace(state.AccessToken))
            throw new InvalidOperationException("Sign in to your DroidBox account first.");

        if (string.IsNullOrWhiteSpace(state.DeviceKey))
        {
            state.DeviceKey = Base64Url(RandomNumberGenerator.GetBytes(32));
            SaveState(state);
        }

        var version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "0.1.0";
        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{ProjectUrl}/functions/v1/register-device");
        AddAuthHeaders(request, state.AccessToken);
        request.Content = JsonContent.Create(new
        {
            device_key = state.DeviceKey,
            device_name = Environment.MachineName,
            app_version = version
        }, options: JsonOptions);

        using var response = await Http.SendAsync(request, cancellationToken);
        var registration = await ReadSuccessAsync<DeviceRegistrationResponse>(response, cancellationToken);
        var deviceId = registration.Device?.Id;
        if (string.IsNullOrWhiteSpace(deviceId))
            throw new InvalidOperationException("The cloud service did not return a registered device ID.");

        state.DeviceId = deviceId;
        SaveState(state);
        return deviceId;
    }

    public async Task<bool> GetAppMetadataSyncEnabledAsync(CancellationToken cancellationToken = default)
    {
        var state = LoadState();
        await EnsureFreshSessionAsync(state, cancellationToken);
        if (string.IsNullOrWhiteSpace(state.AccessToken) || string.IsNullOrWhiteSpace(state.UserId))
            return false;

        var preferences = await GetUserPreferencesAsync(state, cancellationToken);
        return preferences["app_metadata_sync_enabled"] is JsonValue value &&
               value.TryGetValue<bool>(out var enabled) && enabled;
    }

    public async Task SetAppMetadataSyncEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        var state = LoadState();
        await EnsureFreshSessionAsync(state, cancellationToken);
        if (string.IsNullOrWhiteSpace(state.AccessToken) || string.IsNullOrWhiteSpace(state.UserId))
            throw new InvalidOperationException("Sign in to your DroidBox account first.");

        var preferences = await GetUserPreferencesAsync(state, cancellationToken);
        preferences["app_metadata_sync_enabled"] = enabled;

        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{ProjectUrl}/rest/v1/user_preferences?on_conflict=user_id");
        AddAuthHeaders(request, state.AccessToken);
        request.Headers.TryAddWithoutValidation("Prefer", "resolution=merge-duplicates,return=minimal");
        request.Content = JsonContent.Create(new
        {
            user_id = state.UserId,
            preferences,
            updated_at = DateTimeOffset.UtcNow
        }, options: JsonOptions);

        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<int> SyncAppLibraryMetadataAsync(
        IReadOnlyCollection<CloudAppMetadata> localApps,
        CancellationToken cancellationToken = default)
    {
        var state = LoadState();
        await EnsureFreshSessionAsync(state, cancellationToken);
        if (string.IsNullOrWhiteSpace(state.AccessToken) || string.IsNullOrWhiteSpace(state.UserId))
            throw new InvalidOperationException("Sign in to your DroidBox account first.");

        var preferences = await GetUserPreferencesAsync(state, cancellationToken);
        var enabled = preferences["app_metadata_sync_enabled"] is JsonValue value &&
                      value.TryGetValue<bool>(out var syncEnabled) && syncEnabled;
        if (!enabled)
            throw new InvalidOperationException("App metadata sync is off. Enable and save the setting first.");

        var usableApps = localApps
            .Where(app => !string.IsNullOrWhiteSpace(app.PackageName) && app.PackageName.Length <= 255)
            .GroupBy(app => app.PackageName.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.OrderByDescending(app => app.VersionCode ?? 0).First())
            .ToList();
        if (usableApps.Count == 0)
            return 0;

        // Refresh the registration so a device removed from the web console is recreated safely.
        var deviceId = await RegisterCurrentDeviceAsync(cancellationToken);
        state = LoadState();

        var rows = usableApps.Select(app => new
        {
            id = CreateStableMetadataId(deviceId, app.PackageName),
            user_id = state.UserId,
            device_id = deviceId,
            package_name = app.PackageName.Trim(),
            display_name = Limit(app.DisplayName, 160),
            version_name = Limit(app.VersionName, 80),
            version_code = app.VersionCode,
            source = "local_import",
            updated_at = DateTimeOffset.UtcNow
        }).ToArray();

        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{ProjectUrl}/rest/v1/app_library?on_conflict=id");
        AddAuthHeaders(request, state.AccessToken ?? throw new InvalidOperationException("Sign in again to sync app metadata."));
        request.Headers.TryAddWithoutValidation("Prefer", "resolution=merge-duplicates,return=minimal");
        request.Content = JsonContent.Create(rows, options: JsonOptions);

        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return rows.Length;
    }

    private static async Task<JsonObject> GetUserPreferencesAsync(
        PersistedState state,
        CancellationToken cancellationToken)
    {
        var userId = state.UserId ?? throw new InvalidOperationException("Sign in to your DroidBox account first.");
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{ProjectUrl}/rest/v1/user_preferences?select=preferences&user_id=eq.{Uri.EscapeDataString(userId)}");
        AddAuthHeaders(request, state.AccessToken ?? throw new InvalidOperationException("Sign in to your DroidBox account first."));
        using var response = await Http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (document.RootElement.ValueKind == JsonValueKind.Array &&
            document.RootElement.GetArrayLength() > 0 &&
            document.RootElement[0].TryGetProperty("preferences", out var preferenceValue) &&
            preferenceValue.ValueKind == JsonValueKind.Object)
        {
            return JsonNode.Parse(preferenceValue.GetRawText()) as JsonObject ?? new JsonObject();
        }
        return new JsonObject();
    }

    private static string Limit(string? value, int maximum) =>
        string.IsNullOrWhiteSpace(value) ? "" : value.Trim()[..Math.Min(value.Trim().Length, maximum)];

    private static Guid CreateStableMetadataId(string deviceId, string packageName)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{deviceId}:{packageName.Trim().ToLowerInvariant()}"));
        return new Guid(bytes.AsSpan(0, 16));
    }

    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        var state = LoadState();
        if (!string.IsNullOrWhiteSpace(state.AccessToken))
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{ProjectUrl}/auth/v1/logout?scope=local");
            AddAuthHeaders(request, state.AccessToken);
            try
            {
                using var response = await Http.SendAsync(request, cancellationToken);
                // Local credentials are cleared even if the network is unavailable.
                _ = response.StatusCode;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { }
        }

        ClearSession(state);
        SaveState(state);
    }

    private static async Task EnsureFreshSessionAsync(PersistedState state, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(state.RefreshToken))
            return;

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (!string.IsNullOrWhiteSpace(state.AccessToken) && state.ExpiresAtUnix > now + 90)
            return;

        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{ProjectUrl}/auth/v1/token?grant_type=refresh_token");
        request.Headers.TryAddWithoutValidation("apikey", PublishableKey);
        request.Content = JsonContent.Create(new { refresh_token = state.RefreshToken }, options: JsonOptions);
        using var response = await Http.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            ClearSession(state);
            SaveState(state);
            throw new InvalidOperationException("Your DroidBox session expired. Please sign in again.");
        }

        var refreshed = await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions, cancellationToken);
        if (refreshed is null || string.IsNullOrWhiteSpace(refreshed.AccessToken) ||
            string.IsNullOrWhiteSpace(refreshed.RefreshToken))
            throw new InvalidOperationException("The cloud service returned an invalid refreshed session.");

        state.AccessToken = refreshed.AccessToken;
        state.RefreshToken = refreshed.RefreshToken;
        state.ExpiresAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + Math.Max(60, refreshed.ExpiresIn);
        state.UserId = refreshed.User?.Id ?? state.UserId;
        state.Email = refreshed.User?.Email ?? state.Email;
        SaveState(state);
    }

    private static async Task<string> WaitForAuthCodeAsync(
        TcpListener listener,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync(cancellationToken);
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);

            var requestLine = await reader.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(requestLine))
                continue;

            string? header;
            do { header = await reader.ReadLineAsync(cancellationToken); }
            while (!string.IsNullOrEmpty(header));

            var parts = requestLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || !parts[1].StartsWith("/", StringComparison.Ordinal))
            {
                await WriteBrowserResponseAsync(stream, 400, "Invalid callback request.");
                continue;
            }

            var uri = new Uri(new Uri($"http://127.0.0.1:{CallbackPort}"), parts[1]);
            if (!string.Equals(uri.AbsolutePath, CallbackPath, StringComparison.Ordinal))
            {
                await WriteBrowserResponseAsync(stream, 404, "This is not a DroidBox sign-in callback.");
                continue;
            }

            var query = ParseQuery(uri.Query);
            if (query.ContainsKey("error_description") || query.ContainsKey("error"))
            {
                await WriteBrowserResponseAsync(stream, 400, "DroidBox sign-in was not completed. You can close this tab.");
                throw new InvalidOperationException("The sign-in provider did not complete authentication.");
            }

            if (!query.TryGetValue("code", out var code) || string.IsNullOrWhiteSpace(code))
            {
                await WriteBrowserResponseAsync(stream, 400, "No sign-in code was returned. Return to DroidBox and try again.");
                continue;
            }

            await WriteBrowserResponseAsync(stream, 200, "DroidBox sign-in complete. You can close this browser tab and return to the app.");
            return code;
        }
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            var key = Uri.UnescapeDataString(pair[0].Replace('+', ' '));
            var value = pair.Length > 1 ? Uri.UnescapeDataString(pair[1].Replace('+', ' ')) : "";
            values[key] = value;
        }
        return values;
    }

    private static async Task WriteBrowserResponseAsync(NetworkStream stream, int status, string message)
    {
        var html = $"<!doctype html><html><head><meta charset=\"utf-8\"><title>DroidBox sign-in</title></head>" +
                   $"<body style=\"font:16px Segoe UI,Arial,sans-serif;background:#101828;color:#f4f6ff;padding:48px\">" +
                   $"<h2>NKK DroidBox</h2><p>{WebUtility.HtmlEncode(message)}</p></body></html>";
        var bytes = Encoding.UTF8.GetBytes(html);
        var reason = status == 200 ? "OK" : status == 404 ? "Not Found" : "Bad Request";
        var headers = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {status} {reason}\r\nContent-Type: text/html; charset=utf-8\r\n" +
            $"Content-Length: {bytes.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(headers);
        await stream.WriteAsync(bytes);
        await stream.FlushAsync();
    }

    private static void AddAuthHeaders(HttpRequestMessage request, string accessToken)
    {
        request.Headers.TryAddWithoutValidation("apikey", PublishableKey);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        var message = await ReadErrorMessageAsync(response, cancellationToken);
        throw new InvalidOperationException(message);
    }

    private static async Task<T> ReadSuccessAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await EnsureSuccessAsync(response, cancellationToken);
        var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
        if (value is null)
            throw new InvalidOperationException("The cloud service returned an empty response.");
        return value;
    }

    private static async Task<string> ReadErrorMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            using var json = JsonDocument.Parse(text);
            foreach (var key in new[] { "msg", "message", "error_description", "error" })
            {
                if (json.RootElement.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String)
                    return value.GetString() ?? $"Cloud request failed ({(int)response.StatusCode}).";
            }
        }
        catch (JsonException) { }
        return $"Cloud request failed ({(int)response.StatusCode}).";
    }

    private static PersistedState LoadState()
    {
        if (!File.Exists(StatePath))
            return CreateNewState();

        try
        {
            var encrypted = File.ReadAllBytes(StatePath);
            var plain = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            var state = JsonSerializer.Deserialize<PersistedState>(plain, JsonOptions);
            if (state is null || string.IsNullOrWhiteSpace(state.DeviceKey))
                return CreateNewState();

            return state;
        }
        catch (CryptographicException)
        {
            // A Windows account migration or damaged DPAPI file must not permanently block sign-in.
            return CreateNewState();
        }
        catch (JsonException)
        {
            // Recover from a truncated/corrupt session file; the next successful save replaces it.
            return CreateNewState();
        }
    }

    private static PersistedState CreateNewState() =>
        new() { DeviceKey = Base64Url(RandomNumberGenerator.GetBytes(32)) };

    private static void SaveState(PersistedState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        var plain = JsonSerializer.SerializeToUtf8Bytes(state, JsonOptions);
        var encrypted = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
        var temporary = StatePath + ".tmp";
        File.WriteAllBytes(temporary, encrypted);
        File.Move(temporary, StatePath, overwrite: true);
    }

    private static void ClearSession(PersistedState state)
    {
        state.AccessToken = null;
        state.RefreshToken = null;
        state.ExpiresAtUnix = 0;
        state.UserId = null;
        state.Email = null;
        state.DeviceId = null;
    }

    private static string Base64Url(byte[] value) =>
        Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
