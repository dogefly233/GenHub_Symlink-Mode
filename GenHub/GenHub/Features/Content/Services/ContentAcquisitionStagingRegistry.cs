using GenHub.Core.Interfaces.Common;
using GenHub.Core.Models.Results.Content;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace GenHub.Features.Content.Services;

/// <summary>
/// Owns resumable acquisition staging directories for coordinator-managed downloads.
/// A scope lets the orchestrator use a stable per-task directory without changing its public
/// acquisition contract. Callers outside a resumable scope keep the original per-attempt
/// temporary-directory behavior.
/// </summary>
public sealed class ContentAcquisitionStagingRegistry
{
    private static readonly AsyncLocal<string?> CurrentKey = new();

    private readonly IConfigurationProviderService _configurationProvider;
    private readonly ConcurrentDictionary<string, string> _directories = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentAcquisitionStagingRegistry"/> class.
    /// </summary>
    /// <param name="configurationProvider">The configuration provider supplying the staging root.</param>
    public ContentAcquisitionStagingRegistry(IConfigurationProviderService configurationProvider)
    {
        _configurationProvider = configurationProvider;
    }

    /// <summary>
    /// Gets the content key of the current resumable acquisition scope, if any.
    /// </summary>
    public string? CurrentTaskKey => CurrentKey.Value;

    /// <summary>
    /// Computes the stable download task key for a search result.
    /// </summary>
    /// <param name="searchResult">The search result.</param>
    /// <returns>A key that is stable across retries.</returns>
    public static string GetDownloadKey(ContentSearchResult searchResult)
    {
        ArgumentNullException.ThrowIfNull(searchResult);
        return !string.IsNullOrWhiteSpace(searchResult.Id)
            ? $"{searchResult.ProviderName}::{searchResult.Id}"
            : $"{searchResult.ProviderName}::{searchResult.Name}";
    }

    /// <summary>
    /// Starts a scope in which the orchestrator reuses a stable staging directory for the task.
    /// </summary>
    /// <param name="searchResult">The search result being acquired.</param>
    /// <returns>A disposable scope that restores the previous scope.</returns>
    public IDisposable BeginResumableScope(ContentSearchResult searchResult)
    {
        var previous = CurrentKey.Value;
        CurrentKey.Value = GetDownloadKey(searchResult);
        return new Scope(previous);
    }

    /// <summary>
    /// Gets or creates the persistent staging directory for a task key.
    /// </summary>
    /// <param name="contentKey">The task key.</param>
    /// <returns>The staging directory path.</returns>
    public string GetOrCreate(string contentKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentKey);
        var stagingRoot = _configurationProvider.GetDownloadStagingDirectory();
        return _directories.GetOrAdd(contentKey, key =>
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))).ToLowerInvariant();
            var directory = Path.Combine(stagingRoot, "Resume", hash);
            Directory.CreateDirectory(directory);
            return directory;
        });
    }

    /// <summary>
    /// Deletes the staging directory owned by a finished or cancelled task.
    /// </summary>
    /// <param name="contentKey">The task key.</param>
    public void Remove(string contentKey)
    {
        if (string.IsNullOrWhiteSpace(contentKey) || !_directories.TryRemove(contentKey, out var directory))
        {
            return;
        }

        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (IOException)
        {
            // Cleanup is best effort; a later acquisition can reuse the directory.
        }
        catch (UnauthorizedAccessException)
        {
            // Cleanup is best effort.
        }
    }

    private sealed class Scope(string? previous) : IDisposable
    {
        public void Dispose()
        {
            CurrentKey.Value = previous;
        }
    }
}
