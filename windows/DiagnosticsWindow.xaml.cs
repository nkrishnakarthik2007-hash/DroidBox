using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace DroidBox.Windows;
public partial class DiagnosticsWindow : Window
{
    private readonly string _directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DroidBox", "Logs");
    private string _allText = "";
    private readonly DispatcherTimer _refreshTimer;
    private bool _updatingSessionFilter;
    public DiagnosticsWindow()
    {
        InitializeComponent();
        RefreshLogs();
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _refreshTimer.Tick += (_, _) => { if (IsVisible) RefreshLogs(preserveFollow: true); };
        _refreshTimer.Start();
        Closed += (_, _) => _refreshTimer.Stop();
    }
    private void Refresh_Click(object sender, RoutedEventArgs e) => RefreshLogs(preserveFollow: true);
    private void JumpToFirstFailure_Click(object sender, RoutedEventArgs e)
    {
        var lines = LogText.Text.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
        var characterIndex = 0;
        for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            var line = lines[lineIndex];
            if (line.StartsWith("ERROR  ·", StringComparison.OrdinalIgnoreCase))
            {
                LogText.Focus();
                LogText.Select(characterIndex, line.Length);
                LogText.ScrollToLine(lineIndex);
                StatusText.Text = "Jumped to the first detected error in the visible log output.";
                return;
            }
            characterIndex += line.Length + Environment.NewLine.Length;
        }

        StatusText.Text = "No detected error in the visible logs. Try another session or choose All messages.";
    }
    private void PreviousFailure_Click(object sender, RoutedEventArgs e) => NavigateFailure(-1);
    private void NextFailure_Click(object sender, RoutedEventArgs e) => NavigateFailure(1);

    private void NavigateFailure(int direction)
    {
        var lines = LogText.Text.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
        var failures = new List<(int Line, int Start, int Length)>();
        var characterIndex = 0;
        for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            var line = lines[lineIndex];
            if (line.StartsWith("ERROR  ·", StringComparison.OrdinalIgnoreCase))
                failures.Add((lineIndex, characterIndex, line.Length));
            characterIndex += line.Length + Environment.NewLine.Length;
        }

        if (failures.Count == 0)
        {
            StatusText.Text = "No detected errors in the visible logs. Try another session or choose All messages.";
            return;
        }

        var currentLine = LogText.GetLineIndexFromCharacterIndex(LogText.SelectionStart);
        var target = direction > 0
            ? failures.FirstOrDefault(item => item.Line > currentLine)
            : failures.LastOrDefault(item => item.Line < currentLine);
        if (direction > 0 && target == default) target = failures[0];
        if (direction < 0 && target == default) target = failures[^1];

        LogText.Focus();
        LogText.Select(target.Start, target.Length);
        LogText.ScrollToLine(target.Line);
        var position = failures.FindIndex(item => item.Line == target.Line) + 1;
        StatusText.Text = $"Error {position} of {failures.Count} · Use Previous error and Next error to navigate.";
    }

    private void SessionFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && !_updatingSessionFilter) RefreshLogs(preserveFollow: true);
    }
    private const string PowerShellBundleCommand = """
$ErrorActionPreference = 'Stop'
$logDir = Join-Path $env:LOCALAPPDATA 'DroidBox\Logs'
$selectedSession = '__SELECTED_SESSION__'
if (-not (Test-Path -LiteralPath $logDir)) { throw "DroidBox log folder not found: $logDir" }
$recentFiles = Get-ChildItem -LiteralPath $logDir -Filter '*.log' -File | Sort-Object LastWriteTime -Descending
if ($selectedSession -ne 'All recent logs') {
  $files = @($recentFiles | Where-Object { $_.Name -eq $selectedSession } | Select-Object -First 1)
  if (-not $files) { throw "Selected runtime session was not found: $selectedSession. Refresh Diagnostics and copy the command again." }
} else {
  $files = @($recentFiles | Select-Object -First 5)
}
if (-not $files) { throw 'No DroidBox log files found. Launch the APK once, then run this command again.' }
$desktop = [Environment]::GetFolderPath('Desktop')
$zipPath = Join-Path $desktop ("DroidBox-Logs-" + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.zip')
$tempDir = Join-Path $env:TEMP ('DroidBox-Logs-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempDir -Force | Out-Null
try {
  $failureLines = [System.Collections.Generic.List[string]]::new()
  $sessionTimeline = [System.Collections.Generic.List[string]]::new()
  $counts = @{}
  foreach ($file in $files) {
    $content = Get-Content -LiteralPath $file.FullName -Raw
    if ($env:USERPROFILE) { $content = $content.Replace($env:USERPROFILE, '%USERPROFILE%') }
    $content = [regex]::Replace($content, '(?i)Bearer\s+[A-Za-z0-9._~+/-]+=*', 'Bearer [REDACTED]')
    $content = [regex]::Replace($content, '\bgh[pousr]_[A-Za-z0-9_]{20,}\b', '[GITHUB_TOKEN_REDACTED]')
    $content = [regex]::Replace($content, '\bgithub_pat_[A-Za-z0-9_]{20,}\b', '[GITHUB_TOKEN_REDACTED]')
    $content = [regex]::Replace($content, '(?i)(password|passwd|api[_-]?key|access[_-]?token|refresh[_-]?token)\s*[:=]\s*[^\s,;]+', '$1=[REDACTED]')
    Set-Content -LiteralPath (Join-Path $tempDir $file.Name) -Value $content -Encoding UTF8

    $sessionLines = @($content -split '\r?\n')
    $startLine = $sessionLines | Where-Object { $_ -match '(?i)Started PID ' } | Select-Object -First 1
    $exitLine = $sessionLines | Where-Object { $_ -match '(?i)Runtime exited with code ' } | Select-Object -Last 1
    $pidText = if ($startLine -match '(?i)Started PID ([^;\s]+)') { $Matches[1] } else { 'unknown' }
    $processStage = if ($startLine) { 'Started' } else { 'Not confirmed' }
    $androidStage = if ($content -match '(?i)android boot completed|guest boot completed|system boot completed|sys\.boot_completed=1|android guest ready') { 'Boot signal recorded' } elseif ($content -match '(?i)android initialization failed|android initialisation failed|guest boot failed|failed to start system_server') { 'Initialisation error' } else { 'Not confirmed' }
    $apkStage = if ($content -match '(?i)activitynotfoundexception|install_failed|unable to find explicit activity|no activity found|apk launch failed|failed to launch package') { 'Launch error' } elseif ($content -match '(?i)apk launch succeeded|successfully launched package|activity started for package') { 'Launch signal · rendering unverified' } else { 'Not confirmed' }
    $exitState = if ($exitLine -match '(?i)code (-?\d+)') { "Exited with code $($Matches[1])" } elseif ($startLine) { 'No exit event recorded' } else { 'No start event recorded' }
    $firstFailure = $sessionLines | Where-Object { $_ -match '(?i)\[stderr\]|fatal|exception|failed|error|denied|cannot' -and $_ -notmatch '(?i)warning|warn:' } | Select-Object -First 1
    if (-not $firstFailure) { $firstFailure = 'No failure-like line detected' }
    if ($firstFailure.Length -gt 180) { $firstFailure = $firstFailure.Substring(0,177) + '...' }
    $sessionTimeline.Add("$($file.Name) · PID $pidText · Process: $processStage · $exitState")
    $sessionTimeline.Add("   Android: $androidStage · APK: $apkStage")
    $sessionTimeline.Add("   First failure: $firstFailure")
    if ($startLine -and $androidStage -eq 'Not confirmed') { $sessionTimeline.Add('   Suggested next step: inspect earliest runtime output for Android guest startup errors; process start alone does not prove boot.') }
    elseif ($androidStage -eq 'Boot signal recorded' -and $apkStage -eq 'Not confirmed') { $sessionTimeline.Add('   Suggested next step: verify APK installation and launchable activity; rendering remains unverified.') }

    foreach ($line in $sessionLines) {
      if ($line -match '(?i)warning|warn:' -or $line -notmatch '(?i)\[stderr\]|fatal|exception|failed|error|denied|cannot') { continue }
      $category = 'Other'
      if ($line -match '(?i)vcruntime|msvcp|dll was not found|0xc0000135') { $category = 'Missing dependency' }
      elseif ($line -match '(?i)access denied|permission denied|unauthorizedaccess') { $category = 'Permissions' }
      elseif ($line -match '(?i)vulkan|opengl|egl|d3d|renderer|gpu') { $category = 'Graphics' }
      elseif ($line -match '(?i)out of memory|allocation failed|not enough memory') { $category = 'Memory' }
      elseif ($line -match '(?i)address already in use|port already|bind failed') { $category = 'Network / port' }
      elseif ($line -match '(?i)android initialization|android initialisation|guest boot|system_server') { $category = 'Android startup' }
      elseif ($line -match '(?i)activitynotfoundexception|install_failed|apk launch|launch package|no activity found') { $category = 'APK launch' }
      elseif ($line -match '(?i)segmentation fault|access violation|0xc0000005|panic') { $category = 'Runtime crash' }
      if ($counts.ContainsKey($category)) { $counts[$category]++ } else { $counts[$category] = 1 }
      if ($failureLines.Count -lt 12) { $failureLines.Add($line) }
    }
  }

  $summary = [System.Collections.Generic.List[string]]::new()
  $summary.Add('NKK DROIDBOX DIAGNOSTIC SUMMARY')
  $summary.Add("Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss K')")
  $summary.Add("Selected session: $selectedSession")
  $summary.Add("Windows: $([Environment]::OSVersion.VersionString)")
  $summary.Add("Architecture: $env:PROCESSOR_ARCHITECTURE")
  $summary.Add("Log files included: $($files.Count)")
  $summary.Add('')
  $summary.Add('SESSION HEALTH TIMELINE')
  if ($sessionTimeline.Count -eq 0) { $summary.Add('No runtime session events were found.') }
  else { foreach ($entry in $sessionTimeline) { $summary.Add($entry) } }
  $summary.Add('')
  $summary.Add('GROUPED ERROR COUNTS')
  if ($counts.Count -eq 0) { $summary.Add('No error-like entries detected in the included logs.') }
  else { foreach ($key in ($counts.Keys | Sort-Object)) { $summary.Add("$key : $($counts[$key])") } }
  $summary.Add('')
  $summary.Add('FIRST DETECTED FAILURE LINES (up to 12)')
  if ($failureLines.Count -eq 0) { $summary.Add('No failure-like lines detected.') }
  else { foreach ($line in $failureLines) { $summary.Add($line) } }
  $summary.Add('')
  $summary.Add('INTERPRETATION NOTE')
  $summary.Add('A Windows process start or normal process exit does not prove Android guest boot or APK rendering.')
  Set-Content -LiteralPath (Join-Path $tempDir 'diagnostic-summary.txt') -Value $summary -Encoding UTF8

  Compress-Archive -Path (Join-Path $tempDir '*') -DestinationPath $zipPath -Force
  Write-Host "Created diagnostic bundle: $zipPath" -ForegroundColor Green
  Write-Host 'The ZIP contains selected logs, grouped error counts and troubleshooting context. APK files are not included.'
}
finally {
  Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
}
""";

    private string BuildPowerShellBundleCommand()
    {
        var selectedSession = SessionFilter.SelectedItem as string ?? "All recent logs";
        return PowerShellBundleCommand.Replace("__SELECTED_SESSION__", selectedSession.Replace("'", "''"));
    }

    private void CopyPowerShellCommand_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(BuildPowerShellBundleCommand());
            StatusText.Text = "PowerShell command copied · paste it into PowerShell and upload the ZIP it creates on your Desktop.";
            MessageBox.Show(
                "PowerShell command copied.\n\nOpen Windows PowerShell, paste the command and press Enter. It creates a sanitized DroidBox-Logs ZIP on your Desktop. It includes the selected session (or the five most recent logs), grouped error counts and first failure lines. Review the ZIP before sharing it. No GitHub sign-in is needed.",
                "DroidBox diagnostics", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Could not copy the PowerShell command: " + ex.Message;
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
    private void LevelFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) ApplyFilter();
    }
    private void ErrorCategoryFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) ApplyFilter();
    }
    private void RefreshLogs(bool preserveFollow = false)
    {
        var followTail = preserveFollow && Math.Max(0, LogText.ExtentHeight - LogText.ViewportHeight) - LogText.VerticalOffset < 48;
        try
        {
            Directory.CreateDirectory(_directory);
            var files = Directory.GetFiles(_directory, "*.log")
                .OrderByDescending(File.GetLastWriteTimeUtc).Take(8).ToArray();
            var selectedSession = SessionFilter.SelectedItem as string;
            _updatingSessionFilter = true;
            SessionFilter.Items.Clear();
            SessionFilter.Items.Add("All recent logs");
            foreach (var file in files.Where(file => Path.GetFileName(file).StartsWith("runtime-", StringComparison.OrdinalIgnoreCase)))
                SessionFilter.Items.Add(Path.GetFileName(file));
            SessionFilter.SelectedItem = selectedSession is not null && SessionFilter.Items.Contains(selectedSession)
                ? selectedSession : "All recent logs";
            _updatingSessionFilter = false;

            var activeSelection = SessionFilter.SelectedItem as string ?? "All recent logs";
            var visibleFiles = activeSelection == "All recent logs"
                ? files
                : files.Where(file => string.Equals(Path.GetFileName(file), activeSelection, StringComparison.OrdinalIgnoreCase)).ToArray();
            var visibleSessions = visibleFiles
                .Where(file => Path.GetFileName(file).StartsWith("runtime-", StringComparison.OrdinalIgnoreCase))
                .Take(activeSelection == "All recent logs" ? 4 : 1).ToArray();
            SessionScopeText.Text = activeSelection == "All recent logs"
                ? $"Overview · latest {visibleSessions.Length} runtime session(s) · recent log files"
                : $"Focused session · {activeSelection}";
            SessionTimelineText.Text = BuildSessionTimeline(visibleSessions);
            ErrorSummaryText.Text = BuildErrorSummary(visibleFiles);
            if (files.Length == 0)
            {
                _allText = "No runtime logs yet.\r\n\r\nWhen you test an APK, DroidBox records runtime output here.\r\nYou can return to this screen after a test.";
                StatusText.Text = "No log files found · " + _directory + " · Live refresh every 3 seconds";
            }
            else
            {
                var builder = new StringBuilder();
                foreach (var file in visibleFiles)
                {
                    builder.AppendLine("════════ " + Path.GetFileName(file) + " ════════");
                    var lines = File.ReadLines(file).TakeLast(3000);
                    foreach (var line in lines) builder.AppendLine(ExplainLine(line));
                    builder.AppendLine();
                }
                _allText = builder.ToString();
                StatusText.Text = activeSelection == "All recent logs"
                    ? $"{visibleFiles.Length} recent log file(s) · Showing up to 3,000 lines per file · Live refresh every 3 seconds"
                    : $"Session: {activeSelection} · Showing up to 3,000 lines · Live refresh every 3 seconds";
            }
            ApplyFilter();
            if (followTail) LogText.ScrollToEnd();
        }
        catch (Exception ex)
        {
            _allText = "DroidBox could not read its log files.\r\n" + ex.Message;
            StatusText.Text = "Log access failed";
            LogText.Text = _allText;
        }
    }
    private static string BuildErrorSummary(string[] logFiles)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var total = 0;
        foreach (var file in logFiles)
        {
            try
            {
                foreach (var line in File.ReadLines(file).TakeLast(3000))
                {
                    if (!IsFailureLine(line)) continue;
                    total++;
                    var category = CategorizeFailure(line);
                    counts[category] = counts.GetValueOrDefault(category) + 1;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        if (total == 0) return "ERROR SUMMARY  ·  No error-like entries found in recent logs.";
        var top = counts.OrderByDescending(item => item.Value).ThenBy(item => item.Key, StringComparer.Ordinal)
            .Take(4).Select(item => $"{item.Key}: {item.Value}");
        return $"ERROR SUMMARY  ·  {total} error-like entries  ·  " + string.Join("  ·  ", top);
    }

    private static string CategorizeFailure(string line)
    {
        var message = StripPrefix(line);
        if (ContainsAny(message, "vcruntime", "msvcp", "dll was not found", "0xc0000135")) return "Missing dependency";
        if (ContainsAny(message, "access denied", "permission denied", "unauthorizedaccess")) return "Permissions";
        if (ContainsAny(message, "vulkan", "opengl", "egl", "d3d", "renderer", "gpu")) return "Graphics";
        if (ContainsAny(message, "out of memory", "allocation failed", "not enough memory")) return "Memory";
        if (ContainsAny(message, "address already in use", "port already", "bind failed")) return "Network / port";
        if (ContainsAny(message, "android initialization", "android initialisation", "guest boot", "system_server")) return "Android startup";
        if (ContainsAny(message, "activitynotfoundexception", "install_failed", "apk launch", "launch package", "no activity found")) return "APK launch";
        if (ContainsAny(message, "segmentation fault", "access violation", "0xc0000005", "panic")) return "Runtime crash";
        return "Other";
    }

    private static string FormatDuration(TimeSpan elapsed)
        => $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";

    private static string BuildSessionTimeline(string[] sessionFiles)
    {
        if (sessionFiles.Length == 0) return "No runtime sessions recorded yet.";

        var sessions = new List<string>();
        foreach (var file in sessionFiles)
        {
            try
            {
                var lines = File.ReadLines(file).TakeLast(3000).ToArray();
                var start = lines.FirstOrDefault(line => line.Contains("Started PID ", StringComparison.OrdinalIgnoreCase));
                var exit = lines.LastOrDefault(line => line.Contains("Runtime exited with code ", StringComparison.OrdinalIgnoreCase));
                var failureLines = lines.Where(IsFailureLine).ToArray();
                var errors = failureLines.Length;
                var firstFailure = failureLines.FirstOrDefault();
                var timestamp = File.GetLastWriteTime(file).ToString("yyyy-MM-dd HH:mm:ss");
                DateTimeOffset? startedAt = null;
                DateTimeOffset? endedAt = null;
                if (start is not null)
                {
                    var close = start.IndexOf("] ", StringComparison.Ordinal);
                    if (close > 1 && DateTimeOffset.TryParse(start[1..close], out var parsedStart))
                    {
                        startedAt = parsedStart;
                        timestamp = parsedStart.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
                    }
                }
                if (exit is not null)
                {
                    var close = exit.IndexOf("] ", StringComparison.Ordinal);
                    if (close > 1 && DateTimeOffset.TryParse(exit[1..close], out var parsedEnd))
                        endedAt = parsedEnd;
                }

                var pid = "unknown";
                if (start is not null)
                {
                    var pidStart = start.IndexOf("Started PID ", StringComparison.OrdinalIgnoreCase) + "Started PID ".Length;
                    var pidEnd = start.IndexOf(';', pidStart);
                    if (pidEnd < 0) pidEnd = start.Length;
                    pid = start[pidStart..pidEnd].Trim();
                }

                var state = "Start event not recorded";
                if (start is not null && exit is null) state = "Started · no exit event recorded";
                if (exit is not null)
                {
                    var codeStart = exit.IndexOf("code ", StringComparison.OrdinalIgnoreCase) + 5;
                    var codeEnd = exit.IndexOf('.', codeStart);
                    if (codeEnd < 0) codeEnd = exit.Length;
                    var codeText = exit[codeStart..codeEnd].Trim();
                    state = int.TryParse(codeText, out var code)
                        ? code == 0 ? "Exited normally (app rendering unverified)" : "Exited with error code " + code
                        : "Exit event recorded";
                }

                var duration = startedAt.HasValue && endedAt.HasValue && endedAt >= startedAt
                    ? " · Duration " + FormatDuration(endedAt.Value - startedAt.Value)
                    : "";
                var summary = $"{timestamp}  ·  PID {pid}  ·  {state}{duration}  ·  {errors} error-like log line(s)";
                summary += Environment.NewLine + "   " + BuildStageAssessment(lines, start);
                var nextStep = BuildNextStep(lines, start);
                if (nextStep is not null) summary += Environment.NewLine + "   NEXT STEP  ·  " + nextStep;
                if (firstFailure is not null)
                {
                    var firstMessage = StripPrefix(firstFailure);
                    if (firstMessage.Length > 150) firstMessage = firstMessage[..147] + "...";
                    summary += Environment.NewLine + "   FIRST FAILURE  ·  " + firstMessage;
                }
                sessions.Add(summary);
            }
            catch (IOException)
            {
                sessions.Add(Path.GetFileName(file) + "  ·  Log is currently unavailable");
            }
            catch (UnauthorizedAccessException)
            {
                sessions.Add(Path.GetFileName(file) + "  ·  Access to this log was denied");
            }
        }
        return sessions.Count == 0 ? "No readable runtime sessions yet." : string.Join(Environment.NewLine, sessions);
    }

    private static string BuildStageAssessment(string[] lines, string? startEvent)
    {
        var allText = string.Join(Environment.NewLine, lines);
        var windowsStage = startEvent is not null
            ? "Process started"
            : ContainsAny(allText, "process.start", "win32exception", "failed to start runtime", "runtime launch failed")
                ? "Launch error recorded" : "Not confirmed";

        var androidStage = ContainsAny(allText,
            "android boot completed", "guest boot completed", "system boot completed", "sys.boot_completed=1", "android guest ready")
            ? "Boot signal recorded"
            : ContainsAny(allText, "android initialization failed", "android initialisation failed", "guest boot failed", "failed to start system_server")
                ? "Initialisation error recorded" : "Not confirmed";

        var apkStage = ContainsAny(allText,
            "activitynotfoundexception", "install_failed", "unable to find explicit activity", "no activity found", "apk launch failed", "failed to launch package")
            ? "APK launch error recorded"
            : ContainsAny(allText, "apk launch succeeded", "successfully launched package", "activity started for package")
                ? "Launch signal recorded · rendering unverified" : "Not confirmed";

        return $"STAGES  ·  Windows: {windowsStage}  ·  Android: {androidStage}  ·  APK: {apkStage}";
    }

    private static string? BuildNextStep(string[] lines, string? startEvent)
    {
        var log = string.Join(Environment.NewLine, lines);
        if (startEvent is null && ContainsAny(log, "process.start", "win32exception", "failed to start runtime", "runtime launch failed"))
            return "Verify the selected runtime executable exists, then check Windows permissions and required runtime dependencies.";

        if (ContainsAny(log, "android initialization failed", "android initialisation failed", "guest boot failed", "failed to start system_server"))
            return "Inspect the first Android initialisation error and verify the runtime image and configuration files are present.";

        if (ContainsAny(log, "activitynotfoundexception", "install_failed", "unable to find explicit activity", "no activity found", "apk launch failed", "failed to launch package"))
            return "Check the APK installation result and confirm the package contains a launchable activity.";

        if (startEvent is not null && !ContainsAny(log,
            "android boot completed", "guest boot completed", "system boot completed", "sys.boot_completed=1", "android guest ready"))
            return "Windows started the process, but Android boot is not confirmed. Inspect the earliest runtime output for guest startup errors.";

        if (ContainsAny(log, "android boot completed", "guest boot completed", "system boot completed", "sys.boot_completed=1", "android guest ready")
            && !ContainsAny(log, "apk launch succeeded", "successfully launched package", "activity started for package",
                "activitynotfoundexception", "install_failed", "unable to find explicit activity", "no activity found", "apk launch failed", "failed to launch package"))
            return "Android boot signal found, but APK launch is unverified. Retry the app and inspect its package or activity errors.";

        return null;
    }

    private static bool ContainsAny(string source, params string[] patterns)
        => patterns.Any(pattern => source.Contains(pattern, StringComparison.OrdinalIgnoreCase));

    private static bool IsFailureLine(string line)
    {
        var message = StripPrefix(line);
        if (message.Contains("warning", StringComparison.OrdinalIgnoreCase)
            || message.Contains("warn:", StringComparison.OrdinalIgnoreCase)) return false;
        return line.Contains("[stderr]", StringComparison.OrdinalIgnoreCase)
            || message.Contains("fatal", StringComparison.OrdinalIgnoreCase)
            || message.Contains("exception", StringComparison.OrdinalIgnoreCase)
            || message.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || message.Contains("error", StringComparison.OrdinalIgnoreCase)
            || message.Contains("denied", StringComparison.OrdinalIgnoreCase)
            || message.Contains("cannot", StringComparison.OrdinalIgnoreCase);
    }

    private static string ExplainLine(string line)
    {
        var message = StripPrefix(line);
        var hint = GetFailureHint(message);
        var isWarning = message.Contains("warning", StringComparison.OrdinalIgnoreCase)
            || message.Contains("warn:", StringComparison.OrdinalIgnoreCase);
        var isError = !isWarning && (line.Contains("[stderr]", StringComparison.OrdinalIgnoreCase)
            || message.Contains("fatal", StringComparison.OrdinalIgnoreCase)
            || message.Contains("exception", StringComparison.OrdinalIgnoreCase)
            || message.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || message.Contains("error", StringComparison.OrdinalIgnoreCase)
            || message.Contains("denied", StringComparison.OrdinalIgnoreCase)
            || message.Contains("cannot", StringComparison.OrdinalIgnoreCase));

        var level = isError ? "ERROR" : isWarning ? "WARNING"
            : line.Contains("[stdout]", StringComparison.OrdinalIgnoreCase) ? "INFO"
            : line.Contains("[droidbox]", StringComparison.OrdinalIgnoreCase) ? "DROIDBOX" : "";
        if (level.Length == 0) return line;
        return hint is null ? level + "  ·  " + message
            : level + "  ·  " + message + Environment.NewLine + "       POSSIBLE CAUSE  ·  " + hint;
    }

    // These are cautious pattern-based hints, not definitive diagnoses. The original
    // runtime message is always retained so users can share the exact underlying error.
    private static string? GetFailureHint(string message)
    {
        if (message.Contains("VCRUNTIME", StringComparison.OrdinalIgnoreCase)
            || message.Contains("MSVCP", StringComparison.OrdinalIgnoreCase)
            || message.Contains("DLL was not found", StringComparison.OrdinalIgnoreCase)
            || message.Contains("0xc0000135", StringComparison.OrdinalIgnoreCase))
            return "A Windows runtime dependency may be missing. Repair/install the required Microsoft Visual C++ runtime and retry.";
        if (message.Contains("access is denied", StringComparison.OrdinalIgnoreCase)
            || message.Contains("permission denied", StringComparison.OrdinalIgnoreCase)
            || message.Contains("unauthorizedaccess", StringComparison.OrdinalIgnoreCase))
            return "Windows may be blocking access to a file or folder. Check permissions and whether security software quarantined a runtime file.";
        if (message.Contains("no such file", StringComparison.OrdinalIgnoreCase)
            || message.Contains("file not found", StringComparison.OrdinalIgnoreCase)
            || message.Contains("cannot find the path", StringComparison.OrdinalIgnoreCase)
            || message.Contains("config", StringComparison.OrdinalIgnoreCase) && message.Contains("not found", StringComparison.OrdinalIgnoreCase))
            return "A required runtime file, folder or configuration path may be missing. Check the selected runtime folder and bundled files.";
        if (message.Contains("vulkan", StringComparison.OrdinalIgnoreCase)
            || message.Contains("opengl", StringComparison.OrdinalIgnoreCase)
            || message.Contains("egl_", StringComparison.OrdinalIgnoreCase)
            || message.Contains("d3d", StringComparison.OrdinalIgnoreCase)
            || message.Contains("renderer", StringComparison.OrdinalIgnoreCase)
            || message.Contains("gpu", StringComparison.OrdinalIgnoreCase))
            return "The graphics backend or Windows display driver may be incompatible. Check GPU driver support and the runtime's graphics requirements.";
        if (message.Contains("address already in use", StringComparison.OrdinalIgnoreCase)
            || message.Contains("port is already", StringComparison.OrdinalIgnoreCase)
            || message.Contains("bind failed", StringComparison.OrdinalIgnoreCase))
            return "Another process may already be using a required network port or socket. Close the conflicting session and retry.";
        if (message.Contains("out of memory", StringComparison.OrdinalIgnoreCase)
            || message.Contains("allocation failed", StringComparison.OrdinalIgnoreCase)
            || message.Contains("not enough memory", StringComparison.OrdinalIgnoreCase))
            return "The runtime may have run out of available memory. Close heavy applications and retry; this message alone does not identify the exact resource limit.";
        if (message.Contains("unsupported", StringComparison.OrdinalIgnoreCase)
            || message.Contains("not implemented", StringComparison.OrdinalIgnoreCase)
            || message.Contains("unknown option", StringComparison.OrdinalIgnoreCase)
            || message.Contains("unrecognized option", StringComparison.OrdinalIgnoreCase))
            return "This runtime build may not support the requested option or Android feature. Check the runtime version and compatibility notes.";
        if (message.Contains("segmentation fault", StringComparison.OrdinalIgnoreCase)
            || message.Contains("access violation", StringComparison.OrdinalIgnoreCase)
            || message.Contains("0xc0000005", StringComparison.OrdinalIgnoreCase)
            || message.Contains("panic", StringComparison.OrdinalIgnoreCase))
            return "The runtime may have crashed internally. Save the diagnostic bundle and report the full log; avoid repeatedly launching an unstable build.";
        if (message.Contains("adb", StringComparison.OrdinalIgnoreCase)
            || message.Contains("device offline", StringComparison.OrdinalIgnoreCase)
            || message.Contains("emulator", StringComparison.OrdinalIgnoreCase) && message.Contains("not found", StringComparison.OrdinalIgnoreCase))
            return "An Android bridge or guest-device component may be unavailable. Check whether this runtime build includes and starts its Android environment.";
        return null;
    }
    private static string StripPrefix(string line)
    {
        var marker = line.IndexOf("] ", StringComparison.Ordinal);
        return marker >= 0 && marker + 2 < line.Length ? line[(marker + 2)..] : line;
    }
    private void ApplyFilter()
    {
        if (LogText is null) return;
        var selectedLevel = (LevelFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All messages";
        var selectedCategory = (ErrorCategoryFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All categories";
        var query = SearchBox.Text.Trim();
        var lines = _allText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        var filtered = new List<string>();
        var includeFailureContinuation = false;

        foreach (var line in lines)
        {
            var isError = line.StartsWith("ERROR  ·", StringComparison.OrdinalIgnoreCase);
            var isFailureContinuation = line.TrimStart().StartsWith("POSSIBLE CAUSE  ·", StringComparison.OrdinalIgnoreCase);
            var matchesLevel = selectedLevel switch
            {
                "Errors only" => isError || isFailureContinuation,
                "Warnings" => line.Contains("WARNING", StringComparison.OrdinalIgnoreCase),
                "DroidBox only" => line.Contains("DROIDBOX", StringComparison.OrdinalIgnoreCase),
                _ => true
            };

            var matchesCategory = selectedCategory == "All categories"
                || (isError && string.Equals(CategorizeFailure(line), selectedCategory, StringComparison.OrdinalIgnoreCase));
            var includeLine = selectedCategory == "All categories"
                ? matchesLevel
                : matchesLevel && (matchesCategory || (isFailureContinuation && includeFailureContinuation));

            if (query.Length > 0 && !line.Contains(query, StringComparison.OrdinalIgnoreCase))
                includeLine = false;

            if (includeLine) filtered.Add(line);
            includeFailureContinuation = isError && matchesCategory && matchesLevel
                && (query.Length == 0 || line.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        LogText.Text = string.Join(Environment.NewLine, filtered);
        if (selectedCategory != "All categories")
            StatusText.Text = $"Category filter · {selectedCategory} · {filtered.Count} matching visible line(s)";
    }
    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(LogText.Text); StatusText.Text = "Visible logs copied to clipboard."; }
        catch (Exception ex) { StatusText.Text = "Could not copy logs: " + ex.Message; }
    }
    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try { Directory.CreateDirectory(_directory); Process.Start(new ProcessStartInfo("explorer.exe", _directory) { UseShellExecute = true }); }
        catch (Exception ex) { StatusText.Text = "Could not open log folder: " + ex.Message; }
    }
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}