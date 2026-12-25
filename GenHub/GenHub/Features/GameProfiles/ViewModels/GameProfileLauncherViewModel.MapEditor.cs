using GenHub.Core.Constants;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace GenHub.Features.GameProfiles.ViewModels;

/// <summary>
/// Map-editor launch support for the library profile launcher.
/// </summary>
public partial class GameProfileLauncherViewModel
{
    private async Task LaunchMapEditorAsync(GameProfileItemViewModel profile)
    {
        if (!profile.ShowMapEditorButton)
        {
            return;
        }

        var executable = profile.MapEditorExecutable;
        var directories = new List<string>();
        var workspaceDirectory = await profile.ResolveActiveWorkspaceDirectoryAsync();
        if (!string.IsNullOrWhiteSpace(workspaceDirectory))
        {
            directories.Add(workspaceDirectory);
        }

        var gameDirectory = profile.ResolveMapEditorGameDirectory();
        if (!string.IsNullOrWhiteSpace(gameDirectory) &&
            !directories.Contains(gameDirectory, StringComparer.OrdinalIgnoreCase))
        {
            directories.Add(gameDirectory);
        }

        foreach (var directory in directories)
        {
            var executablePath = Path.Combine(directory, executable);
            if (!File.Exists(executablePath))
            {
                continue;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = executablePath,
                    WorkingDirectory = directory,
                    UseShellExecute = true,
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                logger.LogWarning(ex, "Could not launch map editor {Executable} from {Directory}", executable, directory);
                notificationService.ShowError(
                    localizationService.GetString("GameProfiles.Library.MapEditorLaunchFailedTitle", "Could Not Launch Map Editor"),
                    localizationService.GetString("GameProfiles.Library.MapEditorLaunchFailedMessage", "Could not launch {0}: {1}", executable, ex.Message));
            }

            return;
        }

        notificationService.ShowWarning(
            localizationService.GetString("GameProfiles.Library.MapEditorMissingTitle", "Map Editor Not Found"),
            localizationService.GetString("GameProfiles.Library.MapEditorMissingMessage", "Could not find {0} in the workspace or game directory.", executable));
    }
}
