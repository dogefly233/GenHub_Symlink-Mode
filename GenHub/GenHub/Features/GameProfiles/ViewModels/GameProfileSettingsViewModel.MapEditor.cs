using CommunityToolkit.Mvvm.ComponentModel;
using GenHub.Core.Constants;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.GameProfile;
using System;

namespace GenHub.Features.GameProfiles.ViewModels;

/// <summary>
/// Map-editor launch settings for the profile settings view model.
/// </summary>
public partial class GameProfileSettingsViewModel
{
    [ObservableProperty]
    private bool _showMapEditorButton;

    [ObservableProperty]
    private MapEditorChoice _mapEditorChoice = MapEditorChoice.WorldBuilder;

    [ObservableProperty]
    private string _mapEditorCustomExecutable = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the custom executable input should be shown.
    /// </summary>
    public bool IsMapEditorCustomSelected => MapEditorChoice == MapEditorChoice.Custom;

    /// <summary>
    /// Loads the map-editor settings from a saved profile.
    /// </summary>
    /// <param name="profile">The saved game profile.</param>
    public void LoadMapEditorSettings(GameProfile profile)
    {
        ShowMapEditorButton = profile.ShowMapEditorButton ?? false;
        var executable = MapEditorConstants.NormalizeExecutable(profile.MapEditorExecutable);
        if (string.Equals(executable, MapEditorConstants.WorldBuilderExecutable, StringComparison.OrdinalIgnoreCase))
        {
            MapEditorChoice = MapEditorChoice.WorldBuilder;
            MapEditorCustomExecutable = string.Empty;
        }
        else if (string.Equals(executable, MapEditorConstants.WorldBuilderChineseExecutable, StringComparison.OrdinalIgnoreCase))
        {
            MapEditorChoice = MapEditorChoice.WorldBuilderZh;
            MapEditorCustomExecutable = string.Empty;
        }
        else
        {
            MapEditorChoice = MapEditorChoice.Custom;
            MapEditorCustomExecutable = executable;
        }
    }

    /// <summary>
    /// Resolves the configured executable name to save for this profile.
    /// </summary>
    /// <returns>A non-empty executable file name ending in .exe.</returns>
    public string ResolveMapEditorExecutable() => MapEditorChoice switch
    {
        MapEditorChoice.WorldBuilder => MapEditorConstants.WorldBuilderExecutable,
        MapEditorChoice.WorldBuilderZh => MapEditorConstants.WorldBuilderChineseExecutable,
        MapEditorChoice.Custom => MapEditorConstants.NormalizeExecutable(MapEditorCustomExecutable),
        _ => MapEditorConstants.DefaultExecutable,
    };

    partial void OnMapEditorChoiceChanged(MapEditorChoice value)
    {
        OnPropertyChanged(nameof(IsMapEditorCustomSelected));
    }
}
