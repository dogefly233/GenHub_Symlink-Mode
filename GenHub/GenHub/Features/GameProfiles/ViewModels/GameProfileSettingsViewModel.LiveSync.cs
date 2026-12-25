using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GenHub.Core.Models.Workspace;
using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace GenHub.Features.GameProfiles.ViewModels;

/// <summary>
/// Live synchronization state and commands for the profile content page.
/// </summary>
public partial class GameProfileSettingsViewModel
{
    private DispatcherTimer? _liveSyncTimer;
    private string? _lastNotifiedLiveSyncError;

    /// <summary>
    /// Gets or sets a value indicating whether the profile contains live content.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLiveSyncPanel))]
    private bool _hasLiveContent;

    /// <summary>
    /// Gets or sets a value indicating whether a watcher is attached to the current profile workspace.
    /// </summary>
    [ObservableProperty]
    private bool _isLiveSyncAttached;

    /// <summary>
    /// Gets or sets a value indicating whether automatic live synchronization is paused.
    /// </summary>
    [ObservableProperty]
    private bool _isLiveSyncPaused;

    /// <summary>
    /// Gets or sets a value indicating whether a live reconciliation is in progress.
    /// </summary>
    [ObservableProperty]
    private bool _isLiveSyncSyncing;

    /// <summary>
    /// Gets or sets the human-readable live synchronization status.
    /// </summary>
    [ObservableProperty]
    private string _liveSyncStatusText = string.Empty;

    /// <summary>
    /// Gets or sets the last live synchronization error.
    /// </summary>
    [ObservableProperty]
    private string? _liveSyncError;

    /// <summary>
    /// Gets a value indicating whether the watcher controls can be used for the current profile.
    /// </summary>
    public bool CanControlLiveSync => HasLiveContent && IsLiveSyncAttached && _liveSyncService != null;

    /// <summary>
    /// Gets a value indicating whether Live developer options should be shown in the UI.
    /// </summary>
    public bool ShowLiveDeveloperOptions => _configurationProvider?.GetShowLiveDeveloperOptions() ?? false;

    /// <summary>
    /// Gets a value indicating whether the Live sync panel should be shown.
    /// </summary>
    public bool ShowLiveSyncPanel => HasLiveContent && ShowLiveDeveloperOptions;

    /// <summary>
    /// Refreshes the live synchronization panel from the current watcher state.
    /// </summary>
    public void RefreshLiveSyncState()
    {
        var hasLiveContent = EnabledContent.Any(item => item.IsLive);
        if (HasLiveContent != hasLiveContent)
        {
            HasLiveContent = hasLiveContent;
        }

        OnPropertyChanged(nameof(CanControlLiveSync));
        if (!hasLiveContent)
        {
            IsLiveSyncAttached = false;
            IsLiveSyncPaused = false;
            IsLiveSyncSyncing = false;
            LiveSyncError = null;
            LiveSyncStatusText = string.Empty;
            _lastNotifiedLiveSyncError = null;
            return;
        }

        if (_liveSyncService == null || string.IsNullOrWhiteSpace(CurrentProfileId))
        {
            IsLiveSyncAttached = false;
            IsLiveSyncPaused = false;
            IsLiveSyncSyncing = false;
            LiveSyncError = null;
            LiveSyncStatusText = GetLiveSyncText(
                "GameProfiles.Content.LiveSync.Status.NotWatching",
                "Not watching this profile yet");
            return;
        }

        var status = _liveSyncService.GetStatus(CurrentProfileId);
        IsLiveSyncAttached = status.IsAttached;
        IsLiveSyncPaused = status.IsPaused;
        IsLiveSyncSyncing = status.IsSyncing;
        LiveSyncError = status.LastError;
        LiveSyncStatusText = BuildLiveSyncStatusText(status);
        OnPropertyChanged(nameof(CanControlLiveSync));

        if (!string.IsNullOrWhiteSpace(status.LastError))
        {
            if (!string.Equals(status.LastError, _lastNotifiedLiveSyncError, StringComparison.Ordinal))
            {
                _lastNotifiedLiveSyncError = status.LastError;
                _localNotificationService.ShowError(
                    GetLiveSyncText("GameProfiles.Content.LiveSync.ErrorTitle", "Live sync failed"),
                    status.LastError);
            }
        }
        else
        {
            _lastNotifiedLiveSyncError = null;
        }
    }

    private void StartLiveSyncMonitoring()
    {
        if (_liveSyncService == null || _liveSyncTimer != null)
        {
            return;
        }

        _liveSyncTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1),
        };
        _liveSyncTimer.Tick += OnLiveSyncTimerTick;
        _liveSyncTimer.Start();
        RefreshLiveSyncState();
    }

    private void StopLiveSyncMonitoring()
    {
        if (_liveSyncTimer == null)
        {
            return;
        }

        _liveSyncTimer.Stop();
        _liveSyncTimer.Tick -= OnLiveSyncTimerTick;
        _liveSyncTimer = null;
    }

    private void OnLiveSyncTimerTick(object? sender, EventArgs e) => RefreshLiveSyncState();

    /// <summary>
    /// Pauses or resumes automatic live reconciliation for the active workspace.
    /// </summary>
    [RelayCommand]
    private void ToggleLiveSyncPause()
    {
        if (!CanControlLiveSync || string.IsNullOrWhiteSpace(CurrentProfileId))
        {
            return;
        }

        _liveSyncService!.SetPaused(CurrentProfileId, !IsLiveSyncPaused);
        RefreshLiveSyncState();
    }

    /// <summary>
    /// Forces a full live reconciliation for the active workspace.
    /// </summary>
    /// <returns>A task representing the lazy command.</returns>
    [RelayCommand]
    private async Task ResyncLiveNowAsync()
    {
        if (!CanControlLiveSync || string.IsNullOrWhiteSpace(CurrentProfileId))
        {
            return;
        }

        var result = await _liveSyncService!.SyncNowAsync(CurrentProfileId).ConfigureAwait(true);
        if (!result.Success)
        {
            var message = result.FirstError ?? GetLiveSyncText(
                "GameProfiles.Content.LiveSync.ErrorTitle",
                "Live sync failed");
            _localNotificationService.ShowError(
                GetLiveSyncText("GameProfiles.Content.LiveSync.ErrorTitle", "Live sync failed"),
                message);
        }

        RefreshLiveSyncState();
    }

    private string BuildLiveSyncStatusText(LiveWorkspaceSyncStatus status)
    {
        if (!status.IsAttached)
        {
            return GetLiveSyncText(
                "GameProfiles.Content.LiveSync.Status.NotWatching",
                "Not watching this profile yet");
        }

        if (status.IsSyncing)
        {
            return GetLiveSyncText(
                "GameProfiles.Content.LiveSync.Status.Syncing",
                "Synchronizing...");
        }

        if (!string.IsNullOrWhiteSpace(status.LastError))
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                GetLiveSyncText("GameProfiles.Content.LiveSync.Status.Error", "Sync failed: {0}"),
                status.LastError);
        }

        if (status.IsPaused)
        {
            return GetLiveSyncText(
                "GameProfiles.Content.LiveSync.Status.Paused",
                "Live synchronization is paused");
        }

        if (status.LastSyncedAtUtc is { } lastSyncedAtUtc)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                GetLiveSyncText("GameProfiles.Content.LiveSync.Status.Synced", "Synced at {0}"),
                lastSyncedAtUtc.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture));
        }

        return GetLiveSyncText(
            "GameProfiles.Content.LiveSync.Status.Watching",
            "Watching source folders");
    }

    private void RefreshLiveDeveloperOptionsVisibility()
    {
        OnPropertyChanged(nameof(ShowLiveDeveloperOptions));
        OnPropertyChanged(nameof(ShowLiveSyncPanel));
    }

    private string GetLiveSyncText(string key, string fallback, params object?[] arguments)
    {
        var message = _localizationService?.GetString(key, arguments ?? []);
        return string.IsNullOrWhiteSpace(message) || string.Equals(message, key, StringComparison.Ordinal)
            ? string.Format(CultureInfo.CurrentCulture, fallback, arguments ?? [])
            : message;
    }
}
