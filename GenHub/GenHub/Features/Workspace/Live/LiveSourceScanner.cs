using GenHub.Core.Models.Enums;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace GenHub.Features.Workspace.Live;

/// <summary>
/// Enumerates live content folders without following reparse points and without
/// descending into known tool or VCS directories.
/// </summary>
internal static class LiveSourceScanner
{
    private static readonly HashSet<string> _ignoredDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", ".svn", ".hg", ".vs", ".vscode", "bin", "obj", "node_modules", ".genhub",
    };

    private static readonly HashSet<string> _ignoredFileExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".tmp", ".log", ".pdb",
    };

    /// <summary>
    /// Enumerates the files under <paramref name="root"/> that belong in a workspace.
    /// </summary>
    /// <param name="root">The absolute live content root.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The discovered files, excluding ignored entries and user-data targets.</returns>
    public static IReadOnlyList<LiveSourceFile> Enumerate(string root, CancellationToken cancellationToken)
    {
        var results = new List<LiveSourceFile>();
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(root));

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var directory = pending.Pop();

            if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                continue;
            }

            EnumerateDirectories(directory, pending);
            EnumerateFiles(directory, root, results, cancellationToken);
        }

        return results;
    }

    /// <summary>
    /// Maps a relative path to the same install target the manifest builder uses.
    /// Only <see cref="ContentInstallTarget.Workspace"/> entries are linked by live mode.
    /// </summary>
    /// <param name="relativePath">The path relative to the content root.</param>
    /// <returns>The resolved install target.</returns>
    public static ContentInstallTarget ResolveInstallTarget(string relativePath)
    {
        var extension = Path.GetExtension(relativePath).ToLowerInvariant();

        if (extension == ".map" ||
            ((extension == ".tga" || extension == ".wak") &&
             relativePath.Contains("maps", StringComparison.OrdinalIgnoreCase)))
        {
            return ContentInstallTarget.UserMapsDirectory;
        }

        if (extension == ".rep")
        {
            return ContentInstallTarget.UserReplaysDirectory;
        }

        if (extension == ".bmp" &&
            relativePath.Contains("screenshots", StringComparison.OrdinalIgnoreCase))
        {
            return ContentInstallTarget.UserScreenshotsDirectory;
        }

        return ContentInstallTarget.Workspace;
    }

    /// <summary>
    /// Validates one watcher-reported path as a workspace file from the live root.
    /// </summary>
    /// <param name="root">The absolute live content root.</param>
    /// <param name="absolutePath">A changed file path reported by the watcher.</param>
    /// <param name="file">The validated file descriptor.</param>
    /// <returns><c>true</c> when the path is a live workspace file; otherwise, <c>false</c>.</returns>
    public static bool TryCreateFile(string root, string absolutePath, out LiveSourceFile file)
    {
        file = default!;
        try
        {
            var fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            var fullPath = Path.GetFullPath(absolutePath);
            var relative = Path.GetRelativePath(fullRoot, fullPath);
            if (relative == "." ||
                relative == ".." ||
                relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                Path.IsPathRooted(relative))
            {
                return false;
            }

            var segments = relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0 ||
                segments.Take(segments.Length - 1).Any(_ignoredDirectoryNames.Contains) ||
                _ignoredFileExtensions.Contains(Path.GetExtension(fullPath)))
            {
                return false;
            }

            // The full scan skips reparse-point directories. Do the same for a dirty path so
            // an incremental update cannot follow an intermediate junction outside the root.
            var currentDirectory = new DirectoryInfo(Path.GetDirectoryName(fullPath)!);
            while (currentDirectory != null &&
                   !string.Equals(currentDirectory.FullName, fullRoot, StringComparison.OrdinalIgnoreCase))
            {
                if (!currentDirectory.Exists ||
                    (currentDirectory.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    return false;
                }

                currentDirectory = currentDirectory.Parent;
            }

            var info = new FileInfo(fullPath);
            if (!info.Exists || (info.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                return false;
            }

            var normalizedRelative = relative.Replace('\\', '/');
            if (ResolveInstallTarget(normalizedRelative) != ContentInstallTarget.Workspace)
            {
                return false;
            }

            file = new LiveSourceFile(normalizedRelative, info.FullName, info.Length);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return false;
        }
    }

    private static void EnumerateDirectories(DirectoryInfo parent, Stack<DirectoryInfo> pending)
    {
        try
        {
            foreach (var child in parent.EnumerateDirectories())
            {
                if (_ignoredDirectoryNames.Contains(child.Name))
                {
                    continue;
                }

                pending.Push(child);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An unreadable directory is skipped; the rest of the tree still mounts.
        }
    }

    private static void EnumerateFiles(
        DirectoryInfo directory,
        string root,
        List<LiveSourceFile> results,
        CancellationToken cancellationToken)
    {
        try
        {
            foreach (var file in directory.EnumerateFiles())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (_ignoredFileExtensions.Contains(file.Extension))
                {
                    continue;
                }

                if ((file.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    // Do not mount a source symlink; it can point outside the live root
                    // and would bypass the root containment check.
                    continue;
                }

                var relativePath = Path.GetRelativePath(root, file.FullName).Replace('\\', '/');
                if (ResolveInstallTarget(relativePath) != ContentInstallTarget.Workspace)
                {
                    continue;
                }

                results.Add(new LiveSourceFile(relativePath, file.FullName, file.Length));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort; a locked or unreadable directory is skipped.
        }
    }
}
