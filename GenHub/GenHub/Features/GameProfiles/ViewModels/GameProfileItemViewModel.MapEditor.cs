using CommunityToolkit.Mvvm.Input;
using GenHub.Core.Constants;
using GenHub.Core.Models.GameProfile;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace GenHub.Features.GameProfiles.ViewModels;

/// <summary>
/// Map-editor settings and launch availability for a library profile item.
/// </summary>
public partial class GameProfileItemViewModel
{
    /// <summary>
    /// Gets a value indicating whether the profile shows the map-editor launch button.
    /// </summary>
    public bool ShowMapEditorButton => (LibraryProfile as GameProfile)?.ShowMapEditorButton == true;

    /// <summary>
    /// Gets the normalized map-editor executable configured for this profile.
    /// </summary>
    public string MapEditorExecutable =>
        MapEditorConstants.NormalizeExecutable((LibraryProfile as GameProfile)?.MapEditorExecutable);

    /// <summary>
    /// Gets or sets the callback that launches the map editor for this profile.
    /// </summary>
    public Func<GameProfileItemViewModel, Task>? MapEditorLaunchAction { get; set; }

    /// <summary>
    /// Launches the profile's configured map editor from the active workspace or game directory.
    /// </summary>
    /// <returns>A task representing the launch operation.</returns>
    /// <summary>
    /// Resolves the active workspace directory for this profile, when it exists.
    /// </summary>
    /// <returns>The workspace directory, or null when no active workspace is available.</returns>
    internal async Task<string?> ResolveActiveWorkspaceDirectoryAsync()
    {
        if (string.IsNullOrWhiteSpace(ActiveWorkspaceId) || _workspaceManager == null)
        {
            return null;
        }

        var workspacesResult = await _workspaceManager.GetAllWorkspacesAsync();
        if (!workspacesResult.Success || workspacesResult.Data == null)
        {
            return null;
        }

        var workspace = workspacesResult.Data.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, ActiveWorkspaceId, StringComparison.OrdinalIgnoreCase));
        if (workspace == null || string.IsNullOrWhiteSpace(workspace.WorkspacePath) || !Directory.Exists(workspace.WorkspacePath))
        {
            return null;
        }

        return workspace.WorkspacePath;
    }

    /// <summary>
    /// Resolves the game installation directory for the map editor fallback.
    /// </summary>
    /// <returns>The game directory, or null when no candidate exists.</returns>
    internal string? ResolveMapEditorGameDirectory() => ResolveGameDirectory();

    [RelayCommand]
    private Task LaunchMapEditorAsync() => MapEditorLaunchAction?.Invoke(this) ?? Task.CompletedTask;
}
