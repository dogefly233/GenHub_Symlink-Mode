using System;

namespace GenHub.Core.Constants;

/// <summary>
/// Defaults and normalization rules for the map-editor executable setting.
/// </summary>
public static class MapEditorConstants
{
    /// <summary>The standard English WorldBuilder executable.</summary>
    public const string WorldBuilderExecutable = "WorldBuilder.exe";

    /// <summary>The Simplified Chinese WorldBuilder executable.</summary>
    public const string WorldBuilderChineseExecutable = "WorldBuilderZH.exe";

    /// <summary>The default map-editor executable.</summary>
    public const string DefaultExecutable = WorldBuilderExecutable;

    /// <summary>
    /// Normalizes a user-provided executable name, keeping only the file name and adding a missing .exe suffix.
    /// </summary>
    /// <param name="executable">The configured executable name.</param>
    /// <returns>A non-empty executable file name ending in .exe.</returns>
    public static string NormalizeExecutable(string? executable)
    {
        var trimmed = (executable ?? string.Empty).Trim().Trim('"');
        var lastSeparator = Math.Max(trimmed.LastIndexOf('/'), trimmed.LastIndexOf('\\'));
        var fileName = lastSeparator >= 0 ? trimmed[(lastSeparator + 1)..] : trimmed;
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return DefaultExecutable;
        }

        return fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? fileName
            : fileName + ".exe";
    }
}
