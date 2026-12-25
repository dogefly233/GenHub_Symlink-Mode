using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GenHub.Core.Constants;
using GenHub.Core.Interfaces.GameProfiles;
using GenHub.Core.Interfaces.Manifest;
using GenHub.Core.Interfaces.Workspace;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.GameProfile;
using GenHub.Core.Models.Manifest;
using GenHub.Infrastructure.Converters;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace GenHub.Features.GameProfiles.ViewModels;

/// <summary>
/// Read-only profile metadata for the library detail pane.
/// </summary>
public partial class GameProfileItemViewModel
{
    private IContentManifestPool? _manifestPool;
    private IWorkspaceManager? _workspaceManager;

    [ObservableProperty]
    private bool _isEnabledContentPanelOpen;

    /// <summary>Gets the enabled non-engine content entries shown in the inline details panel.</summary>
    public ObservableCollection<EnabledContentInfo> EnabledContentItems { get; } = [];

    /// <summary>Gets a value indicating whether the enabled-content panel has content names to show.</summary>
    public bool HasEnabledContentItems => EnabledContentItems.Count > 0;

    /// <summary>
    /// Gets the game name without replacing the user's profile name.
    /// </summary>
    public string LibraryGameName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(LibraryProfile.GameClient?.Name))
            {
                return LibraryProfile.GameClient.Name;
            }

            if (!string.IsNullOrWhiteSpace(SourceTypeName))
            {
                return SourceTypeName;
            }

            return GetLibraryText("GameProfiles.Library.UnknownGame", "Game profile");
        }
    }

    /// <summary>
    /// Gets the display version, retaining intentional suppression of local/default versions.
    /// </summary>
    public string LibraryVersion => GameVersion ?? Version;

    /// <summary>
    /// Gets one metadata line, omitting the game name when the profile title already supplies it.
    /// </summary>
    public string LibraryHeaderMetadata
    {
        get
        {
            var gameName = LibraryGameName.Trim();
            var version = LibraryVersion.Trim();
            var profileName = Name?.Trim() ?? string.Empty;
            if (TitleIdentifiesGame(profileName, gameName))
            {
                return version;
            }

            if (string.IsNullOrEmpty(version))
            {
                return gameName;
            }

            return string.Concat(gameName, GameProfileLibraryConstants.MetadataSeparator, version);
        }
    }

    /// <summary>
    /// Gets the current process/preparation state without claiming file validation.
    /// </summary>
    public string LibraryLaunchStatus
    {
        get
        {
            if (IsProcessRunning)
            {
                return GetLibraryText("GameProfiles.Library.Running", "Running");
            }

            if (IsPreparingWorkspace)
            {
                return GetLibraryText("GameProfiles.Library.Preparing", "Preparing workspace…");
            }

            return GetLibraryText("GameProfiles.Library.LaunchAvailable", "Available to launch");
        }
    }

    /// <summary>
    /// Gets the effective launch mode shown beside the launch action.
    /// </summary>
    public string LibraryLaunchMethod => UseSteamLaunch
        ? GetLibraryText("GameProfiles.Library.SteamLaunch", "Launch through Steam")
        : GetLibraryText("GameProfiles.Library.LocalLaunch", "Local launch");

    /// <summary>
    /// Gets the number of enabled mod/patch entries in this profile.
    /// </summary>
    public int LibraryModCount => CountEnabledContentTypes("mod", "patch");

    /// <summary>
    /// Gets the number of enabled add-on entries in this profile.
    /// </summary>
    public int LibraryAddonCount => CountEnabledContentTypes("addon", "skin", "languagepack");

    /// <summary>
    /// Gets the number of enabled content entries other than engine, mods/patches and add-ons.
    /// </summary>
    public int LibraryOtherContentCount
    {
        get
        {
            var ids = LibraryProfile.EnabledContentIds ?? [];
            return ids.Count(id => IsOtherContentType(GetEnabledContentType(id)));
        }
    }

    /// <summary>
    /// Gets the local date the profile was last launched, or an empty string when it was never played.
    /// </summary>
    public string LibraryLastPlayed => LastPlayedAt is { } lastPlayed
        ? FormatLastPlayed(lastPlayed, TimeZoneInfo.Local, CultureInfo.CurrentCulture)
        : string.Empty;

    /// <summary>
    /// Gets a value indicating whether the profile has been played.
    /// </summary>
    public bool HasLibraryLastPlayed => LastPlayedAt.HasValue;

    /// <summary>
    /// Gets the user-editable introduction shown on the profile home page.
    /// </summary>
    public string LibraryDescription => LibraryProfile.Description ?? string.Empty;

    /// <summary>
    /// Initializes the enabled-content display with immediate fallback names.
    /// </summary>
    /// <param name="manifestPool">The content manifest pool, when available.</param>
    public void InitializeEnabledContent(IContentManifestPool? manifestPool)
    {
        _manifestPool = manifestPool;
        ApplyEnabledContentManifests(null);
    }

    /// <summary>
    /// Sets the workspace manager used to resolve the currently prepared workspace folder.
    /// </summary>
    /// <param name="workspaceManager">The workspace manager, when available.</param>
    public void SetWorkspaceManager(IWorkspaceManager? workspaceManager)
    {
        _workspaceManager = workspaceManager;
        OpenWorkspaceFolderCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Applies a shared manifest snapshot to the enabled-content list.
    /// </summary>
    /// <param name="manifests">A shared manifest lookup keyed by manifest ID, or null for fallback names.</param>
    public void ApplyEnabledContentManifests(IReadOnlyDictionary<string, ContentManifest>? manifests)
    {
        var ids = LibraryProfile.EnabledContentIds ?? [];
        ReplaceEnabledContentItems(BuildEnabledContentItems(ids, manifests));
    }

    /// <summary>
    /// Loads display names for enabled content entries and fills an immediate manifest-id fallback.
    /// </summary>
    /// <param name="manifestPool">The content manifest pool, when available.</param>
    /// <returns>A task representing the lookup.</returns>
    public async Task RefreshEnabledContentItemsAsync(IContentManifestPool? manifestPool)
    {
        _manifestPool = manifestPool;
        ApplyEnabledContentManifests(null);
        if (manifestPool == null)
        {
            return;
        }

        try
        {
            var manifestsResult = await manifestPool.GetAllManifestsAsync();
            if (!manifestsResult.Success || manifestsResult.Data == null)
            {
                return;
            }

            var manifests = manifestsResult.Data
                .Where(manifest => manifest != null)
                .GroupBy(manifest => manifest.Id.Value, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
            ApplyEnabledContentManifests(manifests);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or NotSupportedException)
        {
            Debug.WriteLine($"Could not load enabled content names: {ex.Message}");
        }
    }

    /// <summary>
    /// Gets the latest saved profile snapshot behind the library captions.
    /// </summary>
    internal IGameProfile LibraryProfile => _libraryProfile ?? Profile;

    /// <summary>
    /// Formats a last played timestamp as a short date in the given time zone, treating unspecified kinds as UTC.
    /// </summary>
    /// <param name="timestamp">The saved last played timestamp.</param>
    /// <param name="timeZone">The time zone to show the date in.</param>
    /// <param name="culture">The culture that formats the date.</param>
    /// <returns>The short date string.</returns>
    internal static string FormatLastPlayed(DateTime timestamp, TimeZoneInfo timeZone, CultureInfo culture)
    {
        var utc = timestamp.Kind == DateTimeKind.Local
            ? timestamp.ToUniversalTime()
            : DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone).ToString("d", culture);
    }

    /// <summary>
    /// Refreshes captions when saved profile data or application language changes.
    /// </summary>
    internal void NotifyLibraryPropertiesChanged()
    {
        NotifyLibraryCaptionsChanged();
        OnPropertyChanged(nameof(LibraryVersion));
        OnPropertyChanged(nameof(LibraryProfile));
        OnPropertyChanged(nameof(LibraryModCount));
        OnPropertyChanged(nameof(LibraryAddonCount));
        OnPropertyChanged(nameof(LibraryOtherContentCount));
        OnPropertyChanged(nameof(LibraryDescription));
        OnPropertyChanged(nameof(ShowMapEditorButton));
        OnPropertyChanged(nameof(MapEditorExecutable));
    }

    /// <summary>
    /// Refreshes localized captions without signaling a saved profile change.
    /// </summary>
    internal void NotifyLibraryCaptionsChanged()
    {
        OnPropertyChanged(nameof(LibraryGameName));
        OnPropertyChanged(nameof(LibraryHeaderMetadata));
        OnPropertyChanged(nameof(LibraryLaunchStatus));
        OnPropertyChanged(nameof(LibraryLaunchMethod));
    }

    private static bool TitleIdentifiesGame(string profileName, string gameName)
    {
        if (!profileName.StartsWith(gameName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return profileName.Length == gameName.Length || !char.IsLetterOrDigit(profileName[gameName.Length]);
    }

    private static string GetLibraryText(string key, string fallback)
    {
        return LocalizationConverterHelper.GetLocalizedOrDefault(
            LocalizationConverterHelper.ResolveLocalizationService(),
            key,
            fallback);
    }

    private static string GetEnabledContentType(string manifestId)
    {
        var segments = manifestId.Split('.');
        return segments.Length >= 4 ? segments[3] : string.Empty;
    }

    private static string GetFallbackContentName(string manifestId)
    {
        var segments = manifestId.Split('.');
        return segments.Length > 0 && !string.IsNullOrWhiteSpace(segments[^1])
            ? segments[^1]
            : manifestId;
    }

    private static bool IsOtherContentType(string contentType) =>
        contentType is not ("gameclient" or "gameinstallation" or "mod" or "patch" or "addon" or "skin" or "languagepack");

    private static void OpenFolder(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Debug.WriteLine($"Could not open profile folder '{directory}': {ex.Message}");
        }
    }

    private IReadOnlyList<EnabledContentInfo> BuildEnabledContentItems(
        IReadOnlyList<string> ids,
        IReadOnlyDictionary<string, ContentManifest>? manifests)
    {
        var items = new List<EnabledContentInfo>();
        foreach (var id in ids)
        {
            var contentType = GetEnabledContentType(id);
            if (contentType is not ("mod" or "patch" or "addon" or "skin" or "languagepack"))
            {
                continue;
            }

            var name = manifests != null && manifests.TryGetValue(id, out var manifest) && !string.IsNullOrWhiteSpace(manifest.Name)
                ? manifest.Name
                : GetFallbackContentName(id);
            items.Add(new EnabledContentInfo(name, GetEnabledContentKind(contentType)));
        }

        return items;
    }

    private string GetEnabledContentKind(string contentType) => contentType switch
    {
        "mod" or "patch" => GetLibraryText("GameProfiles.Library.Summary.Mods", "Mod"),
        "addon" or "skin" or "languagepack" => GetLibraryText("GameProfiles.Library.Summary.Addons", "Add-ons"),
        _ => GetLibraryText("GameProfiles.Library.Summary.Other", "Other"),
    };

    private void ReplaceEnabledContentItems(IReadOnlyList<EnabledContentInfo> items)
    {
        void Apply()
        {
            EnabledContentItems.Clear();
            foreach (var item in items)
            {
                EnabledContentItems.Add(item);
            }

            OnPropertyChanged(nameof(HasEnabledContentItems));
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            Apply();
        }
        else
        {
            Dispatcher.UIThread.Post(Apply);
        }
    }

    [RelayCommand]
    private void ToggleEnabledContentPanel() => IsEnabledContentPanelOpen = !IsEnabledContentPanelOpen;

    [RelayCommand(CanExecute = nameof(CanOpenWorkspaceFolder))]
    private async Task OpenWorkspaceFolderAsync()
    {
        if (string.IsNullOrWhiteSpace(ActiveWorkspaceId) || _workspaceManager == null)
        {
            return;
        }

        var workspacesResult = await _workspaceManager.GetAllWorkspacesAsync();
        if (!workspacesResult.Success || workspacesResult.Data == null)
        {
            return;
        }

        var workspace = workspacesResult.Data.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, ActiveWorkspaceId, StringComparison.OrdinalIgnoreCase));
        if (workspace == null || string.IsNullOrWhiteSpace(workspace.WorkspacePath) || !Directory.Exists(workspace.WorkspacePath))
        {
            return;
        }

        OpenFolder(workspace.WorkspacePath);
    }

    private bool CanOpenWorkspaceFolder() => IsWorkspacePrepared && _workspaceManager != null;

    [RelayCommand]
    private void OpenGameFolder()
    {
        OpenFolder(ResolveGameDirectory() ?? GetUserDataDirectory());
    }

    [RelayCommand]
    private void OpenMapsFolder() =>
        OpenFolder(Path.Combine(GetUserDataDirectory(), GameSettingsConstants.FolderNames.Maps));

    [RelayCommand]
    private void OpenScreenshotsFolder() =>
        OpenFolder(Path.Combine(GetUserDataDirectory(), GameSettingsConstants.FolderNames.Screenshots));

    [RelayCommand]
    private void OpenDataFolder() => OpenFolder(GetUserDataDirectory());

    private int CountEnabledContentTypes(params string[] contentTypes)
    {
        var ids = LibraryProfile.EnabledContentIds ?? [];
        return ids.Count(id => contentTypes.Contains(GetEnabledContentType(id), StringComparer.OrdinalIgnoreCase));
    }

    private string? ResolveGameDirectory()
    {
        var candidates = new[]
        {
            LibraryProfile.CustomExecutablePath,
            LibraryProfile.ExecutablePath,
            LibraryProfile.GameClient?.ExecutablePath,
            LibraryProfile.GameClient?.WorkingDirectory,
            (LibraryProfile as GameProfile)?.WorkingDirectory,
        };

        foreach (var path in candidates)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var directory = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
            {
                return directory!;
            }
        }

        return null;
    }

    private string GetUserDataDirectory()
    {
        var gameType = LibraryProfile.GameClient?.GameType ?? GameType.ZeroHour;
        var dataFolder = gameType == GameType.Generals
            ? GameSettingsConstants.FolderNames.Generals
            : GameSettingsConstants.FolderNames.ZeroHour;

        string baseDirectory;
        if (OperatingSystem.IsWindows())
        {
            baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }
        else if (OperatingSystem.IsMacOS())
        {
            baseDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Library",
                "Application Support");
        }
        else
        {
            var xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            baseDirectory = !string.IsNullOrWhiteSpace(xdgDataHome)
                ? xdgDataHome
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        }

        return Path.Combine(baseDirectory, dataFolder);
    }
}
