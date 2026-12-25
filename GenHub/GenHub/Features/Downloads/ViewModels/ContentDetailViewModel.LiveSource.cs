using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using GenHub.Core.Constants;
using GenHub.Core.Extensions;
using GenHub.Core.Messages;
using GenHub.Core.Models.Content;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.Manifest;
using GenHub.Core.Models.Results.Content;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GenHub.Features.Downloads.ViewModels;

/// <summary>
/// Exports downloaded snapshot content into a loose folder and registers it as a Live development source.
/// </summary>
public partial class ContentDetailViewModel
{
    private string? _liveResumeTargetDirectory;
    private string? _liveResumeTaskKey;

    /// <summary>
    /// Gets or sets a value indicating whether a Live source export is in progress.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportLiveSource))]
    [NotifyPropertyChangedFor(nameof(CanDownloadToFolder))]
    private bool _isExportingLiveSource;

    /// <summary>
    /// Gets or sets a value indicating whether the primary download action should create a Live source.
    /// </summary>
    [ObservableProperty]
    private bool _isLiveDownloadSelected = userSettingsService?.Get().DownloadGenLauncherAsLive ?? false;

    /// <summary>
    /// Gets or sets a value indicating whether Live download developer options should be shown.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownloadLiveSource))]
    private bool _isLiveDeveloperOptionsVisible = configurationProvider?.GetShowLiveDeveloperOptions() ?? false;

    /// <summary>
    /// Gets a value indicating whether the selected downloaded content can be exported as a Live source.
    /// </summary>
    public bool CanExportLiveSource =>
        IsDownloaded &&
        !IsExportingLiveSource &&
        contentStorageService != null &&
        localContentService != null &&
        IsLiveExportType(SelectedDownloadableItem?.ContentType ?? SelectedContentType);

    /// <summary>
    /// Gets a value indicating whether the current GenLauncher content can be downloaded directly
    /// into a loose Live source without writing CAS.
    /// </summary>
    public bool CanDownloadLiveSource =>
        IsLiveDeveloperOptionsVisible &&
        genLauncherProvider != null &&
        localContentService != null &&
        configurationProvider != null &&
        !string.IsNullOrWhiteSpace(configurationProvider.GetLiveSourceDirectory()) &&
        !IsDownloading &&
        !IsDownloaded &&
        (SelectedDownloadableItem == null || SelectedDownloadableItem.File != null) &&
        string.Equals(searchResult.ProviderName, PublisherTypeConstants.GenLauncher, StringComparison.OrdinalIgnoreCase) &&
        IsLiveExportType(SelectedDownloadableItem?.ContentType ?? SelectedContentType);

    /// <summary>
    /// Gets a value indicating whether the selected content can be downloaded or copied to a manually chosen folder.
    /// </summary>
    public bool CanDownloadToFolder =>
        !IsDownloading &&
        !IsExportingLiveSource &&
        contentStorageService != null &&
        !IsDownloaded &&
        (SelectedDownloadableItem == null || SelectedDownloadableItem.File != null);

    private static string SanitizeDirectoryName(string? name)
    {
        var value = string.IsNullOrWhiteSpace(name) ? "LiveSource" : name.Trim();
        var invalid = Path.GetInvalidFileNameChars();
        value = new string(value.Select(character => invalid.Contains(character) ? '_' : character).ToArray());
        value = value.Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(value) ? "LiveSource" : value;
    }

    private static bool IsLiveExportType(ContentType contentType) =>
        contentType is ContentType.Mod or ContentType.Patch or ContentType.Addon;

    private static bool ContainsAnyEntry(string directory)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(directory).Any();
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
        catch (IOException)
        {
            return true;
        }
    }

    partial void OnIsLiveDownloadSelectedChanged(bool value)
    {
        WeakReferenceMessenger.Default.Send(new LiveDownloadModeChangedMessage(value));
        _ = SaveLiveDownloadModeAsync(value);
    }

    private async Task SaveLiveDownloadModeAsync(bool enabled)
    {
        if (userSettingsService == null)
        {
            return;
        }

        try
        {
            await userSettingsService.TryUpdateAndSaveAsync(settings =>
            {
                settings.DownloadGenLauncherAsLive = enabled;
                return true;
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not save the GenLauncher Live download mode");
        }
    }

    /// <summary>
    /// Exports the selected downloaded snapshot into a user-chosen loose folder and registers it as Live content.
    /// </summary>
    /// <returns>A task representing the export command.</returns>
    [RelayCommand]
    private async Task ExportLiveSourceAsync()
    {
        if (!CanExportLiveSource)
        {
            return;
        }

        var title = GetLocalizedString("Downloads.ContentDetail.ExportLiveSourceFailedTitle", "Could not create Live source");
        try
        {
            var manifestId = SelectedDownloadableItem?.DownloadedManifestId;
            if (string.IsNullOrWhiteSpace(manifestId))
            {
                manifestId = await contentStateService.GetLocalManifestIdAsync(searchResult, _cts.Token);
            }

            if (string.IsNullOrWhiteSpace(manifestId))
            {
                notificationService.ShowError(
                    title,
                    GetLocalizedString(
                        "Downloads.ContentDetail.ExportLiveSourceNotDownloaded",
                        "Download this content before exporting it as a Live source."));
                return;
            }

            var manifestResult = await manifestPool.GetManifestAsync(ManifestId.Create(manifestId), _cts.Token);
            if (!manifestResult.Success || manifestResult.Data == null)
            {
                var error = manifestResult.FirstError ?? GetLocalizedString(
                    "Downloads.ContentDetail.ExportLiveSourceFailedMessage",
                    "Could not load the downloaded manifest.");
                notificationService.ShowError(title, error);
                return;
            }

            var manifest = manifestResult.Data;
            if (!IsLiveExportType(manifest.ContentType))
            {
                notificationService.ShowError(
                    title,
                    GetLocalizedString(
                        "Downloads.ContentDetail.ExportLiveSourceUnsupported",
                        "Only Mod, Patch, and Addon can be exported as Live sources."));
                return;
            }

            var targetDirectory = await PickLiveSourceFolderAsync(manifest.Name);
            if (string.IsNullOrWhiteSpace(targetDirectory))
            {
                notificationService.ShowError(
                    title,
                    GetLocalizedString(
                        "Downloads.ContentDetail.LiveDownloadOptionUnavailable",
                        "Live download is not available for this content or the Live source directory is not configured."));
                return;
            }

            IsExportingLiveSource = true;
            var retrieved = await contentStorageService!.RetrieveContentAsync(manifest.Id, targetDirectory, _cts.Token);
            if (!retrieved.Success)
            {
                var error = retrieved.FirstError ?? GetLocalizedString(
                    "Downloads.ContentDetail.ExportLiveSourceFailedMessage",
                    "Could not export the downloaded content.");
                notificationService.ShowError(title, error);
                return;
            }

            var live = await localContentService!.RegisterLiveSourceAsync(
                targetDirectory,
                manifest.Name,
                manifest.ContentType,
                manifest.TargetGame,
                new LocalContentOptions
                {
                    SourceMode = ContentSourceMode.Live,
                    NormalizeInactiveArchives = false,
                },
                _cts.Token);
            if (!live.Success)
            {
                var error = live.FirstError ?? GetLocalizedString(
                    "Downloads.ContentDetail.ExportLiveSourceFailedMessage",
                    "Could not register the exported folder as Live content.");
                notificationService.ShowError(title, error);
                return;
            }

            notificationService.ShowSuccess(
                GetLocalizedString("Downloads.ContentDetail.ExportLiveSourceSuccessTitle", "Live source created"),
                FormatLocalizedString(
                    "Downloads.ContentDetail.ExportLiveSourceSuccessMessage",
                    "Live source created at '{0}'.",
                    targetDirectory));
        }
        catch (OperationCanceledException)
        {
            // The detail view was closed while exporting.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to export downloaded content as a Live source");
            notificationService.ShowError(title, ex.Message);
        }
        finally
        {
            IsExportingLiveSource = false;
        }
    }

    /// <summary>
    /// Downloads GenLauncher content directly into a loose Live source folder without writing CAS.
    /// </summary>
    /// <returns>A task representing the direct Live download command.</returns>
    [RelayCommand]
    private async Task DownloadLiveSourceAsync()
    {
        var pendingResumeKey = _liveResumeTaskKey;
        _liveResumeTaskKey = null;
        if (!CanDownloadLiveSource)
        {
            if (pendingResumeKey != null)
            {
                WeakReferenceMessenger.Default.Send(new ContentDownloadCompletedMessage(
                    pendingResumeKey,
                    null,
                    PublisherTypeConstants.GenLauncher,
                    null,
                    false));
            }

            return;
        }

        var title = GetLocalizedString("Downloads.ContentDetail.DownloadLiveSourceFailedTitle", "Could not download Live source");
        string? targetDirectory = null;
        string? taskKey = null;
        CancellationTokenSource? taskCts = null;
        var taskStarted = false;
        var liveRegistrationCompleted = false;
        try
        {
            var targetContent = SelectedDownloadableItem?.File is { } selectedFile
                ? CreateFileSearchResult(selectedFile)
                : searchResult;
            var manifestResult = await genLauncherProvider!.ResolveLiveContentAsync(targetContent, _cts.Token);
            if (!manifestResult.Success || manifestResult.Data == null)
            {
                var error = manifestResult.FirstError ?? GetLocalizedString(
                    "Downloads.ContentDetail.DownloadLiveSourceFailedMessage",
                    "Could not resolve GenLauncher content.");
                notificationService.ShowError(title, error);
                return;
            }

            var manifest = manifestResult.Data;
            if (!IsLiveExportType(manifest.ContentType))
            {
                notificationService.ShowError(
                    title,
                    GetLocalizedString(
                        "Downloads.ContentDetail.ExportLiveSourceUnsupported",
                        "Only Mod, Patch, and Addon can be exported as Live sources."));
                return;
            }

            targetDirectory = _liveResumeTargetDirectory ?? CreateLiveSourceTargetDirectory(manifest.Name);
            if (string.IsNullOrWhiteSpace(targetDirectory))
            {
                return;
            }

            _liveResumeTargetDirectory = null;
            taskKey = $"live::{manifest.Id.Value}";
            taskCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            taskStarted = downloadCoordinator.TryRegisterExternalDownload(
                taskKey,
                taskCts.Cancel,
                () => _ = DownloadLiveSourceAsync(),
                () => DiscardLiveResumeTarget(targetDirectory));
            if (taskStarted)
            {
                WeakReferenceMessenger.Default.Send(new ContentDownloadStartedMessage(
                    taskKey,
                    manifest.Id.Value,
                    PublisherTypeConstants.GenLauncher,
                    manifest.Name));
            }

            IsDownloading = true;
            DownloadProgress = 0;
            DownloadStatusMessage = ContentConstants.StartingDownloadStatusMessage;
            var progress = new Progress<ContentAcquisitionProgress>(item =>
            {
                var statusForTask = item.FormatProgressStatus();
                if (taskStarted && taskKey != null)
                {
                    WeakReferenceMessenger.Default.Send(new ContentDownloadProgressMessage(
                        taskKey,
                        manifest.Id.Value,
                        PublisherTypeConstants.GenLauncher,
                        manifest.Name,
                        Math.Clamp(item.ProgressPercentage, 0, 100),
                        statusForTask));
                }

                Dispatcher.UIThread.Post(() =>
                {
                    if (_disposed || !IsDownloading)
                    {
                        return;
                    }

                    var percent = (int)Math.Round(item.ProgressPercentage);
                    if (percent >= DownloadProgress)
                    {
                        DownloadProgress = percent;
                    }

                    var status = statusForTask;
                    if (!string.Equals(status, DownloadStatusMessage, StringComparison.Ordinal))
                    {
                        DownloadStatusMessage = status;
                    }
                });
            });

            var prepared = await genLauncherProvider.PrepareLiveContentAsync(
                manifest,
                targetDirectory,
                progress,
                taskCts.Token);
            if (!prepared.Success)
            {
                var error = prepared.FirstError ?? GetLocalizedString(
                    "Downloads.ContentDetail.DownloadLiveSourceFailedMessage",
                    "Could not download GenLauncher content.");
                notificationService.ShowError(title, error);
                return;
            }

            var live = await localContentService!.RegisterLiveSourceAsync(
                targetDirectory,
                manifest.Name,
                manifest.ContentType,
                manifest.TargetGame,
                new LocalContentOptions
                {
                    SourceMode = ContentSourceMode.Live,
                    NormalizeInactiveArchives = false,
                },
                taskCts.Token);
            if (!live.Success)
            {
                var error = live.FirstError ?? GetLocalizedString(
                    "Downloads.ContentDetail.DownloadLiveSourceFailedMessage",
                    "Could not register the downloaded folder as Live content.");
                notificationService.ShowError(title, error);
                return;
            }

            DownloadProgress = 100;
            DownloadStatusMessage = ContentConstants.DownloadCompleteStatusMessage;
            liveRegistrationCompleted = true;
            notificationService.ShowSuccess(
                GetLocalizedString("Downloads.ContentDetail.ExportLiveSourceSuccessTitle", "Live source created"),
                FormatLocalizedString(
                    "Downloads.ContentDetail.ExportLiveSourceSuccessMessage",
                    "Live source created at '{0}'.",
                    targetDirectory));
        }
        catch (OperationCanceledException)
        {
            // The detail view was closed while downloading.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to download GenLauncher content directly as a Live source");
            notificationService.ShowError(title, ex.Message);
        }
        finally
        {
            if (taskStarted && taskKey != null)
            {
                downloadCoordinator.UnregisterExternalDownload(taskKey);
                var keepForResume = downloadCoordinator.IsPausedDownload(taskKey);
                if (keepForResume)
                {
                    _liveResumeTargetDirectory = targetDirectory;
                    _liveResumeTaskKey = taskKey;
                }

                WeakReferenceMessenger.Default.Send(new ContentDownloadCompletedMessage(
                    taskKey,
                    null,
                    PublisherTypeConstants.GenLauncher,
                    null,
                    liveRegistrationCompleted));
            }

            taskCts?.Dispose();

            if (!liveRegistrationCompleted &&
                !downloadCoordinator.IsPausedDownload(taskKey ?? string.Empty) &&
                !string.IsNullOrWhiteSpace(targetDirectory) &&
                Directory.Exists(targetDirectory))
            {
                try
                {
                    Directory.Delete(targetDirectory, recursive: true);
                }
                catch (Exception cleanupException)
                {
                    logger.LogWarning(cleanupException, "Could not remove incomplete Live source folder {Directory}", targetDirectory);
                }
            }

            if (!taskStarted && pendingResumeKey != null)
            {
                WeakReferenceMessenger.Default.Send(new ContentDownloadCompletedMessage(
                    pendingResumeKey,
                    null,
                    PublisherTypeConstants.GenLauncher,
                    null,
                    false));
            }

            IsDownloading = false;
        }
    }

    private void DiscardLiveResumeTarget(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return;
        }

        if (string.Equals(_liveResumeTargetDirectory, directory, StringComparison.OrdinalIgnoreCase))
        {
            _liveResumeTargetDirectory = null;
        }

        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not remove discarded Live source folder {Directory}", directory);
        }
    }

    /// <summary>
    /// Downloads or copies the selected content into a manually chosen folder without registering a Live source.
    /// </summary>
    /// <returns>A task representing the manual download-to-folder command.</returns>
    [RelayCommand]
    private async Task DownloadToFolderAsync()
    {
        if (!CanDownloadToFolder)
        {
            return;
        }

        var title = GetLocalizedString("Downloads.ContentDetail.DownloadToFolderFailedTitle", "Could not download to folder");
        string? taskKey = null;
        CancellationTokenSource? taskCts = null;
        var taskStarted = false;
        var completed = false;
        try
        {
            var wasDownloaded = IsDownloaded;
            var useDirectGenLauncher = !wasDownloaded &&
                                       genLauncherProvider != null &&
                                       string.Equals(searchResult.ProviderName, PublisherTypeConstants.GenLauncher, StringComparison.OrdinalIgnoreCase);
            ContentManifest? manifest = null;
            if (wasDownloaded)
            {
                var manifestId = SelectedDownloadableItem?.DownloadedManifestId;
                if (string.IsNullOrWhiteSpace(manifestId))
                {
                    manifestId = await contentStateService.GetLocalManifestIdAsync(searchResult, _cts.Token);
                }

                if (string.IsNullOrWhiteSpace(manifestId))
                {
                    notificationService.ShowError(title, GetLocalizedString("Downloads.ContentDetail.DownloadToFolderFailedMessage", "Could not load the downloaded manifest."));
                    return;
                }

                var manifestResult = await manifestPool.GetManifestAsync(ManifestId.Create(manifestId), _cts.Token);
                if (!manifestResult.Success || manifestResult.Data == null)
                {
                    var error = manifestResult.FirstError ?? GetLocalizedString("Downloads.ContentDetail.DownloadToFolderFailedMessage", "Could not load the downloaded manifest.");
                    notificationService.ShowError(title, error);
                    return;
                }

                manifest = manifestResult.Data;
            }
            else if (useDirectGenLauncher)
            {
                var targetContent = SelectedDownloadableItem?.File is { } selectedFile
                    ? CreateFileSearchResult(selectedFile)
                    : searchResult;
                var manifestResult = await genLauncherProvider!.ResolveLiveContentAsync(targetContent, _cts.Token);
                if (!manifestResult.Success || manifestResult.Data == null)
                {
                    var error = manifestResult.FirstError ?? GetLocalizedString("Downloads.ContentDetail.DownloadToFolderFailedMessage", "Could not resolve GenLauncher content.");
                    notificationService.ShowError(title, error);
                    return;
                }

                manifest = manifestResult.Data;
            }

            var targetDirectory = await PickContentFolderAsync(
                manifest?.Name ?? SelectedDownloadableItem?.Name ?? searchResult.Name,
                "Downloads.ContentDetail.DownloadToFolderPickerTitle",
                "Select a parent folder for this content",
                "Downloads.ContentDetail.DownloadToFolderFailedTitle",
                "Could not download to folder");
            if (string.IsNullOrWhiteSpace(targetDirectory))
            {
                return;
            }

            if (wasDownloaded || useDirectGenLauncher)
            {
                taskKey = $"manual::{manifest?.Id.Value ?? searchResult.Id}";
                taskCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
                taskStarted = downloadCoordinator.TryRegisterExternalDownload(taskKey, taskCts.Cancel);
                if (taskStarted)
                {
                    WeakReferenceMessenger.Default.Send(new ContentDownloadStartedMessage(
                        taskKey,
                        manifest?.Id.Value,
                        null,
                        manifest?.Name));
                }
            }

            var operationToken = taskCts?.Token ?? _cts.Token;
            IsDownloading = true;
            DownloadProgress = 0;
            DownloadStatusMessage = ContentConstants.StartingDownloadStatusMessage;
            var progress = new Progress<ContentAcquisitionProgress>(item =>
            {
                if (taskStarted && taskKey != null)
                {
                    WeakReferenceMessenger.Default.Send(new ContentDownloadProgressMessage(
                        taskKey,
                        manifest?.Id.Value,
                        null,
                        manifest?.Name,
                        Math.Clamp(item.ProgressPercentage, 0, 100),
                        item.FormatProgressStatus()));
                }

                Dispatcher.UIThread.Post(() =>
                {
                    if (_disposed || !IsDownloading)
                    {
                        return;
                    }

                    var percent = (int)Math.Round(item.ProgressPercentage);
                    if (percent >= DownloadProgress)
                    {
                        DownloadProgress = percent;
                    }

                    var status = item.FormatProgressStatus();
                    if (!string.Equals(status, DownloadStatusMessage, StringComparison.Ordinal))
                    {
                        DownloadStatusMessage = status;
                    }
                });
            });

            if (wasDownloaded)
            {
                if (taskStarted && taskKey != null)
                {
                    WeakReferenceMessenger.Default.Send(new ContentDownloadProgressMessage(
                        taskKey,
                        manifest!.Id.Value,
                        null,
                        manifest.Name,
                        50,
                        GetLocalizedString("Downloads.Tasks.Copying", "Copying downloaded content...")));
                }

                var retrieved = await contentStorageService!.RetrieveContentAsync(manifest!.Id, targetDirectory, operationToken);
                if (!retrieved.Success)
                {
                    var error = retrieved.FirstError ?? GetLocalizedString("Downloads.ContentDetail.DownloadToFolderFailedMessage", "Could not copy the downloaded content.");
                    notificationService.ShowError(title, error);
                    return;
                }
            }
            else if (useDirectGenLauncher)
            {
                var prepared = await genLauncherProvider!.PrepareLiveContentAsync(manifest!, targetDirectory, progress, operationToken);
                if (!prepared.Success)
                {
                    var error = prepared.FirstError ?? GetLocalizedString("Downloads.ContentDetail.DownloadToFolderFailedMessage", "Could not download GenLauncher content.");
                    notificationService.ShowError(title, error);
                    return;
                }
            }
            else
            {
                var targetContent = SelectedDownloadableItem?.File is { } selectedFile
                    ? CreateFileSearchResult(selectedFile)
                    : searchResult;
                var downloadResult = await downloadCoordinator.DownloadContentAsync(targetContent, progress, operationToken);
                if (!downloadResult.Success || downloadResult.Data == null)
                {
                    var error = downloadResult.FirstError ?? GetLocalizedString("Downloads.ContentDetail.DownloadToFolderFailedMessage", "Could not download the content.");
                    notificationService.ShowError(title, error);
                    return;
                }

                manifest = downloadResult.Data;
                var retrieved = await contentStorageService!.RetrieveContentAsync(manifest.Id, targetDirectory, operationToken);
                if (!retrieved.Success)
                {
                    var error = retrieved.FirstError ?? GetLocalizedString("Downloads.ContentDetail.DownloadToFolderFailedMessage", "Could not copy the downloaded content.");
                    notificationService.ShowError(title, error);
                    return;
                }
            }

            DownloadProgress = 100;
            DownloadStatusMessage = ContentConstants.DownloadCompleteStatusMessage;
            completed = true;
            notificationService.ShowSuccess(
                GetLocalizedString("Downloads.ContentDetail.DownloadToFolderSuccessTitle", "Downloaded to folder"),
                FormatLocalizedString("Downloads.ContentDetail.DownloadToFolderSuccessMessage", "Content saved to '{0}'.", targetDirectory));
        }
        catch (OperationCanceledException)
        {
            // The detail view was closed while downloading.
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save content to a chosen folder");
            notificationService.ShowError(title, ex.Message);
        }
        finally
        {
            if (taskStarted && taskKey != null)
            {
                downloadCoordinator.UnregisterExternalDownload(taskKey);
                WeakReferenceMessenger.Default.Send(new ContentDownloadCompletedMessage(
                    taskKey,
                    null,
                    null,
                    null,
                    completed));
            }

            taskCts?.Dispose();
            IsDownloading = false;
        }
    }

    private Task<string?> PickLiveSourceFolderAsync(string contentName) =>
        PickContentFolderAsync(
            contentName,
            "Downloads.ContentDetail.ExportLiveSourcePickerTitle",
            "Select a parent folder for the Live source",
            "Downloads.ContentDetail.ExportLiveSourceFailedTitle",
            "Could not create Live source");

    private async Task<string?> PickContentFolderAsync(
        string contentName,
        string titleKey,
        string titleFallback,
        string errorTitleKey,
        string errorTitleFallback)
    {
        var lifetime = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        var topLevel = lifetime?.MainWindow == null ? null : TopLevel.GetTopLevel(lifetime.MainWindow);
        if (topLevel == null)
        {
            return null;
        }

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = GetLocalizedString(titleKey, titleFallback),
            AllowMultiple = false,
        });
        if (folders.Count == 0)
        {
            return null;
        }

        var folderName = SanitizeDirectoryName(contentName);
        var targetDirectory = Path.Combine(folders[0].Path.LocalPath, folderName);
        if (Directory.Exists(targetDirectory) && ContainsAnyEntry(targetDirectory))
        {
            notificationService.ShowError(
                GetLocalizedString(errorTitleKey, errorTitleFallback),
                FormatLocalizedString(
                    "Downloads.ContentDetail.ExportLiveSourceFolderNotEmpty",
                    "The destination folder '{0}' already exists and is not empty.",
                    targetDirectory));
            return null;
        }

        Directory.CreateDirectory(targetDirectory);
        return targetDirectory;
    }

    private string? CreateLiveSourceTargetDirectory(string contentName)
    {
        var root = configurationProvider?.GetLiveSourceDirectory();
        if (string.IsNullOrWhiteSpace(root))
        {
            return null;
        }

        var parent = Path.GetFullPath(root);
        Directory.CreateDirectory(parent);
        var baseName = SanitizeDirectoryName(contentName);
        var candidate = Path.Combine(parent, baseName);
        var suffix = 2;
        while (Directory.Exists(candidate) || File.Exists(candidate))
        {
            candidate = Path.Combine(parent, $"{baseName}-{suffix}");
            suffix++;
        }

        Directory.CreateDirectory(candidate);
        return candidate;
    }
}
