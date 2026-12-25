using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using CommunityToolkit.Mvvm.Input;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.Manifest;
using GenHub.Core.Services.Content;
using GenHub.Features.GameProfiles.ViewModels;
using GenHub.Features.GameProfiles.Views;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Threading.Tasks;

namespace GenHub.Features.Downloads.ViewModels;

/// <summary>
/// Local-content viewing and editing entry points for the content detail view.
/// </summary>
public partial class ContentDetailViewModel
{
    /// <summary>
    /// Gets a value indicating whether the registered content can be opened in the local content editor.
    /// </summary>
    public bool ShowViewAndEditButton =>
        !IsDownloading &&
        searchResult.Data is ContentManifest manifest &&
        IsEditableLocalManifest(manifest);

    private static bool IsEditableLocalManifest(ContentManifest manifest) =>
        string.Equals(manifest.Publisher?.PublisherType, LocalContentService.LocalPublisherType, StringComparison.OrdinalIgnoreCase) ||
        !string.IsNullOrEmpty(manifest.SourcePath);

    /// <summary>
    /// Opens the local content editor for this registered content.
    /// </summary>
    /// <returns>A task representing the dialog operation.</returns>
    [RelayCommand]
    private async Task ViewAndEditAsync()
    {
        if (IsDownloading || contentStorageService == null || localContentService == null)
        {
            ShowViewAndEditUnavailable();
            return;
        }

        var owner = Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
        if (owner == null)
        {
            return;
        }

        try
        {
            var manifestId = await ResolveDownloadedManifestIdAsync();
            if (string.IsNullOrWhiteSpace(manifestId))
            {
                ShowViewAndEditUnavailable();
                return;
            }

            var manifestResult = await manifestPool.GetManifestAsync(ManifestId.Create(manifestId), _cts.Token);
            if (!manifestResult.Success || manifestResult.Data == null)
            {
                ShowViewAndEditUnavailable();
                return;
            }

            var manifest = manifestResult.Data;
            if (!IsEditableLocalManifest(manifest))
            {
                ShowViewAndEditUnavailable();
                return;
            }

            var displayItem = new ContentDisplayItem
            {
                Id = manifest.Id.Value,
                ManifestId = ManifestId.Create(manifest.Id.Value),
                DisplayName = manifest.Name,
                ContentType = manifest.ContentType,
                GameType = manifest.TargetGame,
                InstallationType = GameInstallationType.Unknown,
                Publisher = manifest.Publisher?.Name,
                Version = manifest.Version,
                SourcePath = manifest.SourcePath,
                IsEditable = true,
                IsEnabled = true,
                Manifest = manifest,
            };
            using var editor = new AddLocalContentViewModel(
                localContentService,
                contentStorageService,
                genLauncherNormalizationService,
                dialogService,
                archivePayloadProcessor,
                loggerFactory.CreateLogger<AddLocalContentViewModel>(),
                localizationService,
                configurationProvider);
            await editor.LoadFromManifestAsync(displayItem);

            var window = new AddLocalContentWindow { DataContext = editor };
            var result = await window.ShowDialog<bool>(owner);
            if (!result || editor.CreatedContentItem == null)
            {
                return;
            }

            notificationService.ShowSuccess(
                GetLocalizedString("Common.Notification.ContentUpdated.Title", "Content Updated"),
                FormatLocalizedString(
                    "GameProfiles.Settings.Notification.ContentUpdated.Message",
                    "'{0}' has been updated.",
                    manifest.Name));

            if (editedAction != null)
            {
                await editedAction(editor.CreatedContentItem.ManifestId.Value);
            }
            else
            {
                closeAction?.Invoke();
            }
        }
        catch (OperationCanceledException)
        {
            // Closing the details view during editing is expected.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            logger.LogError(ex, "Failed to open local content editor for {Name}", Name);
            notificationService.ShowError(
                GetLocalizedString("Downloads.ContentDetail.EditUnavailableTitle", "Cannot Edit Content"),
                GetLocalizedString("Downloads.ContentDetail.EditUnavailableMessage", "Only registered local content can be edited."));
        }
    }

    private void ShowViewAndEditUnavailable()
    {
        notificationService.ShowWarning(
            GetLocalizedString("Downloads.ContentDetail.EditUnavailableTitle", "Cannot Edit Content"),
            GetLocalizedString("Downloads.ContentDetail.EditUnavailableMessage", "Only registered local content can be edited."));
    }
}
