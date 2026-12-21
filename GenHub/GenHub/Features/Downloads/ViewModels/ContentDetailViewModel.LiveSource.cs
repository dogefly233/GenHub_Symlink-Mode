using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GenHub.Core.Models.Content;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.Manifest;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace GenHub.Features.Downloads.ViewModels;

/// <summary>
/// Exports downloaded snapshot content into a loose folder and registers it as a Live development source.
/// </summary>
public partial class ContentDetailViewModel
{
    /// <summary>
    /// Gets or sets a value indicating whether a Live source export is in progress.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportLiveSource))]
    private bool _isExportingLiveSource;

    /// <summary>
    /// Gets a value indicating whether the selected downloaded content can be exported as a Live source.
    /// </summary>
    public bool CanExportLiveSource =>
        IsDownloaded &&
        !IsExportingLiveSource &&
        contentStorageService != null &&
        localContentService != null &&
        IsLiveExportType(SelectedDownloadableItem?.ContentType ?? SelectedContentType);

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

    private async Task<string?> PickLiveSourceFolderAsync(string contentName)
    {
        var lifetime = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        var topLevel = lifetime?.MainWindow == null ? null : TopLevel.GetTopLevel(lifetime.MainWindow);
        if (topLevel == null)
        {
            return null;
        }

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = GetLocalizedString(
                "Downloads.ContentDetail.ExportLiveSourcePickerTitle",
                "Select a parent folder for the Live source"),
            AllowMultiple = false,
        });
        if (folders.Count == 0)
        {
            return null;
        }

        var folderName = SanitizeDirectoryName(contentName);
        var targetDirectory = Path.Combine(folders[0].Path.LocalPath, folderName);
        if (Directory.Exists(targetDirectory) &&
            Directory.EnumerateFileSystemEntries(targetDirectory).Any())
        {
            notificationService.ShowError(
                GetLocalizedString("Downloads.ContentDetail.ExportLiveSourceFailedTitle", "Could not create Live source"),
                FormatLocalizedString(
                    "Downloads.ContentDetail.ExportLiveSourceFolderNotEmpty",
                    "The destination folder '{0}' already exists and is not empty.",
                    targetDirectory));
            return null;
        }

        Directory.CreateDirectory(targetDirectory);
        return targetDirectory;
    }
}
