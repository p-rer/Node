using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using Newtonsoft.Json.Linq;

namespace Node.Updater;

internal static class PluginUpdateChecker
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);

    private static readonly HttpClient HttpClient = CreateHttpClient();

    private static bool _initialized;

#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        _ = RunStartupCheckAsync();
    }
#pragma warning restore CA2255

    private static async Task RunStartupCheckAsync()
    {
        try
        {
            var pluginDirectory = GetPluginDirectory();
            var state = PluginUpdateState.Load(pluginDirectory);
            if (state.PendingApplyVersion != null &&
                TryParseVersion(state.PendingApplyVersion, out var pendingVersion) &&
                pendingVersion <= GetCurrentVersion())
            {
                CleanupPendingState(pluginDirectory, state);
                state = new PluginUpdateState();
            }

            if (state.PendingApplyVersion != null)
                return;

            if (DateTime.UtcNow < state.NextCheckNotBeforeUtc)
                return;

            var app = await WaitForApplicationAsync().ConfigureAwait(false);
            if (app == null) return;

            var result = await CheckForUpdateAsync(GetCurrentVersion(), CancellationToken.None)
                .ConfigureAwait(false);
            if (result == null)
                return;

            if (!result.HasUpdate)
                return;

            await app.Dispatcher.BeginInvoke(() => ShowNotification(result, pluginDirectory));
        }
        catch
        {
            // ignore
        }
    }

    private static void ShowNotification(UpdateCheckResult result, string pluginDirectory)
    {
        try
        {
            var window = new UpdateNotificationWindow(result, pluginDirectory);
            window.Show();
        }
        catch
        {
            // ignore
        }
    }

    private static async Task<Application?> WaitForApplicationAsync()
    {
        for (var i = 0; i < 60; i++)
        {
            var app = Application.Current;
            if (app != null) return app;
            await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
        }

        return null;
    }

    internal static Version GetCurrentVersion()
    {
        return Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0, 0);
    }

    internal static string GetPluginDirectory()
    {
        var location = Assembly.GetExecutingAssembly().Location;
        return Path.GetDirectoryName(location) is { Length: > 0 } dir ? dir : AppContext.BaseDirectory;
    }

    internal static async Task<UpdateCheckResult?> CheckForUpdateAsync(
        Version currentVersion,
        CancellationToken cancellationToken)
    {
        try
        {
            var url = "https://github-releases-mirror.fodosoaodosoaoso.workers.dev/releases.json";
            using var response = await HttpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            JObject? latest = null;
            Version? latestVersion = null;
            foreach (var r in JArray.Parse(json).OfType<JObject>())
            {
                if (r.Value<bool?>("draft") == true || r.Value<bool?>("prerelease") == true) continue;

                var tag = r.Value<string>("tag_name");
                if (string.IsNullOrWhiteSpace(tag) || !TryParseVersion(tag, out var v)) continue;

                if (latestVersion == null || v > latestVersion)
                {
                    latest = r;
                    latestVersion = v;
                }
            }

            if (latest == null || latestVersion == null) return null;

            var assetUrl = latest["assets"]?
                .FirstOrDefault(a =>
                    (a.Value<string>("name") ?? "").EndsWith(".ymme", StringComparison.OrdinalIgnoreCase))?
                .Value<string>("browser_download_url");

            return new UpdateCheckResult(
                latestVersion > currentVersion,
                latestVersion,
                latest.Value<string>("html_url"),
                assetUrl,
                latest.Value<string>("body"));
        }
        catch
        {
            return null;
        }
    }

    internal static async Task<string> DownloadAndStageUpdateAsync(
        UpdateCheckResult update, CancellationToken cancellationToken, IProgress<UpdateProgress>? progress = null)
    {
        if (string.IsNullOrEmpty(update.DownloadUrl))
            throw new InvalidOperationException("ダウンロード対象が見つかりませんでした。");

        var pluginDirectory = GetPluginDirectory();
        var stagingDir = Path.Combine(pluginDirectory, ".update-staging", update.LatestVersion.ToString());

        if (Directory.Exists(stagingDir))
            Directory.Delete(stagingDir, true);
        Directory.CreateDirectory(stagingDir);

        var zipPath = Path.Combine(Path.GetTempPath(), $"node-update-{Guid.NewGuid():N}.zip");

        try
        {
            await DownloadUpdateArchiveAsync(update.DownloadUrl, zipPath, cancellationToken, progress)
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            await ExtractUpdateArchiveAsync(zipPath, stagingDir, cancellationToken, progress).ConfigureAwait(false);
        }
        catch
        {
            try
            {
                if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, true);
            }
            catch
            {
                // ステージング削除失敗は無視する。
            }

            throw;
        }
        finally
        {
            try
            {
                if (File.Exists(zipPath)) File.Delete(zipPath);
            }
            catch
            {
                // 一時ファイルの削除失敗は無視する。
            }
        }

        return stagingDir;
    }

    private static async Task DownloadUpdateArchiveAsync(
        string downloadUrl, string zipPath, CancellationToken cancellationToken, IProgress<UpdateProgress>? progress)
    {
        using var response = await HttpClient
            .GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var totalBytes = response.Content.Headers.ContentLength;

        await using var httpStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var fileStream = new FileStream(
            zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var buffer = new byte[81920];
        long completedBytes = 0;
        var lastReportTime = Stopwatch.GetTimestamp();
        ReportProgress();

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var bytesRead = await httpStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (bytesRead == 0) break;
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
            completedBytes += bytesRead;

            var now = Stopwatch.GetTimestamp();
            if (Stopwatch.GetElapsedTime(lastReportTime) >= TimeSpan.FromMilliseconds(150))
            {
                ReportProgress();
                lastReportTime = now;
            }
        }

        await fileStream.FlushAsync(cancellationToken).ConfigureAwait(false);
        ReportProgress();

        void ReportProgress()
        {
            progress?.Report(new UpdateProgress(UpdateStage.Downloading, completedBytes, totalBytes, 0, 0, null));
        }
    }

    private static async Task ExtractUpdateArchiveAsync(
        string zipPath, string stagingDir, CancellationToken cancellationToken, IProgress<UpdateProgress>? progress)
    {
        await using var zipStream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read);

        var entries = archive.Entries
            .Where(entry => !string.IsNullOrEmpty(entry.Name))
            .ToArray();

        var totalBytes = entries.Sum(entry => entry.Length);
        var totalFiles = entries.Length;
        long completedBytes = 0;
        var completedFiles = 0;
        var lastReportTime = Stopwatch.GetTimestamp();
        var stagingRoot = Path.GetFullPath(stagingDir);

        if (!stagingRoot.EndsWith(Path.DirectorySeparatorChar)) stagingRoot += Path.DirectorySeparatorChar;

        progress?.Report(
            new UpdateProgress(UpdateStage.Extracting, completedBytes, totalBytes, completedFiles, totalFiles, null));

        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var relativePath = entry.FullName
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);
            var destinationPath = Path.GetFullPath(Path.Combine(stagingDir, relativePath));
            if (!destinationPath.StartsWith(stagingRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("ZIPファイルに不正なパスが含まれています。");

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(destinationPath);
                continue;
            }

            var destinationDirectory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(destinationDirectory))
                Directory.CreateDirectory(destinationDirectory);

            await using var entryStream = await entry.OpenAsync(cancellationToken);
            await using var outputStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write,
                FileShare.None, 81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            var buffer = new byte[81920];

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var bytesRead = await entryStream
                    .ReadAsync(buffer, cancellationToken)
                    .ConfigureAwait(false);
                if (bytesRead == 0) break;

                await outputStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken)
                    .ConfigureAwait(false);
                completedBytes += bytesRead;

                var now = Stopwatch.GetTimestamp();
                if (Stopwatch.GetElapsedTime(lastReportTime) >= TimeSpan.FromMilliseconds(150))
                {
                    ReportProgress(entry.FullName);
                    lastReportTime = now;
                }
            }

            await outputStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            completedFiles++;

            ReportProgress(entry.FullName);
        }

        progress?.Report(
            new UpdateProgress(UpdateStage.Extracting, completedBytes, totalBytes, completedFiles, totalFiles, null));

        void ReportProgress(string? currentFile)
        {
            progress?.Report(
                new UpdateProgress(UpdateStage.Extracting, completedBytes, totalBytes, completedFiles, totalFiles,
                    currentFile));
        }
    }

    internal static void ScheduleApplyOnNextExit(UpdateCheckResult update, string stagingDir)
    {
        var pluginDirectory = GetPluginDirectory();
        var destinationDirectory = Directory.GetParent(pluginDirectory)?.FullName
                                   ?? throw new InvalidOperationException("プラグインの親ディレクトリを特定できませんでした。");

        var currentProcessId = Environment.ProcessId;
        var scriptPath = Path.Combine(Path.GetTempPath(), $"node-update-apply-{Guid.NewGuid():N}.ps1");
        var stateFilePath = Path.Combine(pluginDirectory, PluginUpdateState.FileName);
        var script = BuildApplyScript(
            currentProcessId, stagingDir, destinationDirectory, stateFilePath, scriptPath);
        File.WriteAllText(scriptPath, script, new UTF8Encoding(true));

        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        try
        {
            using var proc = Process.Start(psi)
                             ?? throw new InvalidOperationException("更新適用プロセスの起動に失敗しました。");
        }
        catch
        {
            try
            {
                if (File.Exists(scriptPath)) File.Delete(scriptPath);
            }
            catch
            {
                // ignore
            }

            throw;
        }

        var state = PluginUpdateState.Load(pluginDirectory);
        state.PendingApplyVersion = update.LatestVersion.ToString();
        state.PendingStagingDirectory = stagingDir;
        state.Save(pluginDirectory);
    }

    private static string EscapePowerShellSingleQuoted(string value)
    {
        return value.Replace("'", "''", StringComparison.Ordinal);
    }

    private static string BuildApplyScript(
        int waitForProcessId,
        string stagingDir,
        string destinationDirectory,
        string stateFilePath,
        string selfPath)
    {
        var escapedDestination = EscapePowerShellSingleQuoted(destinationDirectory);
        var escapedStaging = EscapePowerShellSingleQuoted(stagingDir);
        var escapedState = EscapePowerShellSingleQuoted(stateFilePath);
        var escapedSelf = EscapePowerShellSingleQuoted(selfPath);

        return $"""
                $ErrorActionPreference = 'SilentlyContinue'
                Wait-Process -Id {waitForProcessId} -ErrorAction SilentlyContinue
                Start-Sleep -Seconds 2
                Get-ChildItem -LiteralPath '{escapedStaging}' -Force | Copy-Item -Destination '{escapedDestination}' -Recurse -Force
                Remove-Item -LiteralPath '{escapedStaging}' -Recurse -Force -ErrorAction SilentlyContinue
                Remove-Item -LiteralPath '{escapedState}' -Force -ErrorAction SilentlyContinue
                Remove-Item -LiteralPath '{escapedSelf}' -Force -ErrorAction SilentlyContinue
                """;
    }

    private static void CleanupPendingState(string pluginDirectory, PluginUpdateState state)
    {
        try
        {
            if (state.PendingStagingDirectory != null && Directory.Exists(state.PendingStagingDirectory))
                Directory.Delete(state.PendingStagingDirectory, true);
        }
        catch
        {
            // ignore
        }

        try
        {
            var path = Path.Combine(pluginDirectory, PluginUpdateState.FileName);
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // ignore
        }
    }

    internal static void PostponeCheck(string pluginDirectory)
    {
        var state = PluginUpdateState.Load(pluginDirectory);
        state.NextCheckNotBeforeUtc = DateTime.UtcNow + CheckInterval;
        state.Save(pluginDirectory);
    }

    internal static bool TryParseVersion(string tagName, out Version version)
    {
        var start = 0;
        while (start < tagName.Length && !char.IsAsciiDigit(tagName[start])) start++;

        var span = tagName.AsSpan(start);
        var end = 0;
        while (end < span.Length && (char.IsAsciiDigit(span[end]) || span[end] == '.')) end++;

        return Version.TryParse(span[..end].ToString(), out version!);
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Node-Plugin-Updater");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}

internal sealed record UpdateCheckResult(
    bool HasUpdate,
    Version LatestVersion,
    string? ReleasePageUrl,
    string? DownloadUrl,
    string? ReleaseNotes);

internal enum UpdateStage
{
    Downloading,
    Extracting,
    PreparingApply
}

internal sealed record UpdateProgress(
    UpdateStage Stage,
    long CompletedBytes,
    long? TotalBytes,
    int CompletedFiles,
    int TotalFiles,
    string? CurrentFile);