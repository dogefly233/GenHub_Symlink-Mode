using GenHub.Core.Constants;
using GenHub.Core.Interfaces.Common;
using GenHub.Core.Interfaces.Workspace;
using GenHub.Core.Models.Enums;
using GenHub.Core.Models.Manifest;
using GenHub.Core.Models.Results;
using GenHub.Core.Models.Workspace;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace GenHub.Features.Workspace.Live;

/// <summary>
/// Watches live content roots and triggers a debounced full resync. The rescan is the
/// source of truth; watcher events are only an accelerator, so missing or coalesced
/// events cannot leave the workspace stale.
/// </summary>
public sealed class LiveWorkspaceSyncService(
    LiveWorkspaceMaterializer materializer,
    ILogger<LiveWorkspaceSyncService> logger,
    ILocalizationService? localizationService = null) : ILiveWorkspaceSyncService
{
    private readonly ConcurrentDictionary<string, LiveSession> _sessions = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public OperationResult Attach(WorkspaceInfo workspace, WorkspaceConfiguration configuration) =>
        AttachAsync(workspace, configuration).GetAwaiter().GetResult();

    /// <inheritdoc/>
    public async Task<OperationResult> AttachAsync(
        WorkspaceInfo workspace,
        WorkspaceConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(configuration);
        cancellationToken.ThrowIfCancellationRequested();

        // Wait for the old worker before replacing its session so two applies cannot
        // mutate the same workspace at once.
        await DetachAsync(workspace.Id).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        var liveManifests = configuration.Manifests
            .Where(manifest => manifest.SourceMode == ContentSourceMode.Live)
            .ToList();

        if (liveManifests.Count == 0)
        {
            return OperationResult.CreateSuccess();
        }

        var roots = new List<string>();
        foreach (var manifest in liveManifests)
        {
            var root = ResolveLiveRoot(configuration, manifest);
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                return OperationResult.CreateFailure(
                    GetLiveError(
                        "Workspace.Live.Error.MissingSource",
                        "The live content folder for '{0}' is missing: {1}",
                        manifest.Name,
                        root ?? manifest.SourcePath));
            }

            roots.Add(Path.GetFullPath(root!));
        }

        var snapshotConfiguration = configuration.WithManifests(
            configuration.Manifests.Where(manifest => manifest.SourceMode != ContentSourceMode.Live));

        var session = new LiveSession(
            workspace,
            configuration,
            snapshotConfiguration,
            new CancellationTokenSource());

        try
        {
            foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var watcher = CreateWatcher(root, session);
                session.Watchers.Add(watcher);
            }

            foreach (var watcher in session.Watchers)
            {
                watcher.EnableRaisingEvents = true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            session.Dispose();
            logger.LogError(ex, "[Live] Failed to watch a live content folder for workspace {WorkspaceId}", workspace.Id);
            return OperationResult.CreateFailure(
                GetLiveError(
                    "Workspace.Live.Error.Watch",
                    "Failed to watch live content: {0}",
                    ex.Message));
        }

        _sessions[workspace.Id] = session;
        session.Worker = Task.Run(() => RunAsync(session), CancellationToken.None);

        logger.LogInformation(
            "[Live] Watching {RootCount} live folder(s) for workspace {WorkspaceId}",
            roots.Count,
            workspace.Id);

        return OperationResult.CreateSuccess();
    }

    /// <inheritdoc/>
    public async Task DetachAsync(string workspaceId)
    {
        if (string.IsNullOrWhiteSpace(workspaceId))
        {
            return;
        }

        if (!_sessions.TryRemove(workspaceId, out var session))
        {
            return;
        }

        session.Cancellation.Cancel();
        try
        {
            if (session.Worker != null)
            {
                try
                {
                    await session.Worker.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Normal shutdown.
                }
            }
        }
        finally
        {
            session.Dispose();
            logger.LogInformation("[Live] Stopped watching workspace {WorkspaceId}", workspaceId);
        }
    }

    /// <inheritdoc/>
    public bool IsAttached(string workspaceId) =>
        !string.IsNullOrWhiteSpace(workspaceId) && _sessions.ContainsKey(workspaceId);

    /// <inheritdoc/>
    public LiveWorkspaceSyncStatus GetStatus(string workspaceId)
    {
        if (string.IsNullOrWhiteSpace(workspaceId) ||
            !_sessions.TryGetValue(workspaceId, out var session))
        {
            return new LiveWorkspaceSyncStatus(false, false, false, null, null, 0);
        }

        return session.GetStatus();
    }

    /// <inheritdoc/>
    public void SetPaused(string workspaceId, bool paused)
    {
        if (!string.IsNullOrWhiteSpace(workspaceId) &&
            _sessions.TryGetValue(workspaceId, out var session))
        {
            session.SetPaused(paused);
        }
    }

    /// <inheritdoc/>
    public async Task<OperationResult<bool>> SyncNowAsync(
        string workspaceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(workspaceId) ||
            !_sessions.TryGetValue(workspaceId, out var session))
        {
            return OperationResult<bool>.CreateFailure(
                $"Workspace '{workspaceId}' has no live watcher session.");
        }

        try
        {
            using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                session.Cancellation.Token);

            await session.ApplyLock.WaitAsync(linkedCancellation.Token).ConfigureAwait(false);
            session.BeginSync();
            try
            {
                var result = await materializer.ResyncAsync(
                    session.Workspace,
                    session.Configuration,
                    session.SnapshotConfiguration,
                    linkedCancellation.Token).ConfigureAwait(false);

                var error = result.Success
                    ? null
                    : result.FirstError ?? GetLiveError(
                        "Workspace.Live.Error.Resync",
                        "Live content resync failed: {0}",
                        "unknown");
                session.CompleteSync(error);
                return result.Success
                    ? OperationResult<bool>.CreateSuccess(true)
                    : OperationResult<bool>.CreateFailure(error!);
            }
            catch (OperationCanceledException)
            {
                session.CompleteSync(null);
                throw;
            }
            catch (Exception ex)
            {
                session.CompleteSync(ex.Message);
                throw;
            }
            finally
            {
                session.ApplyLock.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || session.Cancellation.IsCancellationRequested)
        {
            return OperationResult<bool>.CreateFailure(
                GetLiveError(
                    "Workspace.Live.Error.ResyncCancelled",
                    "Live content resync was cancelled."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            logger.LogError(ex, "[Live] Resync failed for workspace {WorkspaceId}", workspaceId);
            return OperationResult<bool>.CreateFailure(
                GetLiveError(
                    "Workspace.Live.Error.Resync",
                    "Live content resync failed: {0}",
                    ex.Message));
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var workspaceId in _sessions.Keys.ToList())
        {
            DetachAsync(workspaceId).GetAwaiter().GetResult();
        }
    }

    private static string? ResolveLiveRoot(WorkspaceConfiguration configuration, ContentManifest manifest)
    {
        if (!string.IsNullOrWhiteSpace(manifest.Id.Value) &&
            configuration.ManifestSourcePaths.TryGetValue(manifest.Id.Value, out var mapped) &&
            !string.IsNullOrWhiteSpace(mapped))
        {
            return mapped;
        }

        return manifest.SourcePath;
    }

    private async Task RunAsync(LiveSession session)
    {
        var cancellationToken = session.Cancellation.Token;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await session.SignalReader.ReadAsync(cancellationToken).ConfigureAwait(false);
                await Task.Delay(LiveContentConstants.DebounceMilliseconds, cancellationToken).ConfigureAwait(false);

                while (session.SignalReader.TryRead(out _))
                {
                    // Drain coalesced events; one rescan covers them all.
                }

                if (session.IsPaused)
                {
                    // Keep dirty paths and the pending full-rescan flag until resume writes
                    // another signal. This prevents source edits while paused from being lost.
                    continue;
                }

                var fullRescan = session.TakeFullRescan();
                var dirtyPaths = session.DrainDirtyPaths();
                if (!fullRescan && dirtyPaths.Count == 0)
                {
                    continue;
                }

                try
                {
                    await session.ApplyLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                    session.BeginSync();
                    try
                    {
                        var result = fullRescan
                            ? await materializer.ResyncAsync(
                                session.Workspace,
                                session.Configuration,
                                session.SnapshotConfiguration,
                                cancellationToken).ConfigureAwait(false)
                            : await materializer.ResyncPathsAsync(
                                session.Workspace,
                                session.Configuration,
                                session.SnapshotConfiguration,
                                dirtyPaths,
                                cancellationToken).ConfigureAwait(false);

                        session.CompleteSync(result.Success ? null : result.FirstError);
                        if (!result.Success)
                        {
                            logger.LogWarning(
                                "[Live] Resync for workspace {WorkspaceId} failed: {Error}",
                                session.Workspace.Id,
                                result.FirstError);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        session.CompleteSync(null);
                        throw;
                    }
                    catch (Exception ex)
                    {
                        session.CompleteSync(ex.Message);
                        throw;
                    }
                    finally
                    {
                        session.ApplyLock.Release();
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    logger.LogError(ex, "[Live] Resync for workspace {WorkspaceId} failed", session.Workspace.Id);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (ObjectDisposedException)
        {
            // The session was detached while the worker was waiting.
        }
    }

    private string GetLiveError(string key, string fallback, params object?[] arguments)
    {
        if (localizationService == null)
        {
            return string.Format(CultureInfo.InvariantCulture, fallback, arguments);
        }

        var message = localizationService.GetString(key, arguments);
        return string.IsNullOrWhiteSpace(message) || string.Equals(message, key, StringComparison.Ordinal)
            ? string.Format(CultureInfo.InvariantCulture, fallback, arguments)
            : message;
    }

    private FileSystemWatcher CreateWatcher(string root, LiveSession session)
    {
        var watcher = new FileSystemWatcher(root)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName |
                           NotifyFilters.DirectoryName |
                           NotifyFilters.LastWrite |
                           NotifyFilters.Size,
            InternalBufferSize = LiveContentConstants.WatcherBufferSize,
            EnableRaisingEvents = false,
        };

        watcher.Created += (_, args) => OnWatcherEvent(session, args.FullPath, removed: false);
        watcher.Changed += (_, args) => OnWatcherEvent(session, args.FullPath, removed: false);
        watcher.Deleted += (_, args) => OnWatcherEvent(session, args.FullPath, removed: true);
        watcher.Renamed += (_, args) =>
        {
            OnWatcherEvent(session, args.OldFullPath, removed: true);
            OnWatcherEvent(session, args.FullPath, removed: false);
        };
        watcher.Error += (_, args) =>
        {
            logger.LogWarning(args.GetException(), "[Live] Watcher error for {Root}; forcing a rescan", root);
            session.RequestFullRescan();
        };

        return watcher;
    }

    private void OnWatcherEvent(LiveSession session, string path, bool removed)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            session.RequestFullRescan();
            return;
        }

        if (Directory.Exists(path))
        {
            session.RequestFullRescan();
            return;
        }

        if (removed && string.IsNullOrEmpty(Path.GetExtension(path)))
        {
            // A deleted directory cannot be distinguished from an extensionless deleted file;
            // use the safe full scan so no stale child entries survive.
            session.RequestFullRescan();
            return;
        }

        session.MarkDirty(path);
    }

    private sealed class LiveSession(
        WorkspaceInfo workspace,
        WorkspaceConfiguration configuration,
        WorkspaceConfiguration snapshotConfiguration,
        CancellationTokenSource cancellation) : IDisposable
    {
        private readonly Channel<byte> _signal = Channel.CreateBounded<byte>(
            new BoundedChannelOptions(1)
            {
                FullMode = BoundedChannelFullMode.DropWrite,
                SingleReader = true,
                SingleWriter = false,
            });

        public WorkspaceInfo Workspace { get; } = workspace;

        public WorkspaceConfiguration Configuration { get; } = configuration;

        public WorkspaceConfiguration SnapshotConfiguration { get; } = snapshotConfiguration;

        public CancellationTokenSource Cancellation { get; } = cancellation;

        public SemaphoreSlim ApplyLock { get; } = new(1, 1);

        public ChannelReader<byte> SignalReader => _signal.Reader;

        public ChannelWriter<byte> SignalWriter => _signal.Writer;

        public List<FileSystemWatcher> Watchers { get; } = [];

        public Task? Worker { get; set; }

        private readonly ConcurrentDictionary<string, byte> _dirtyPaths = new(StringComparer.OrdinalIgnoreCase);

        private int _fullRescanRequested;

        private int _isPaused;

        private int _isSyncing;

        private long _lastSyncedAtUtcTicks;

        private string? _lastError;

        public bool IsPaused => Volatile.Read(ref _isPaused) == 1;

        public void SetPaused(bool paused)
        {
            Volatile.Write(ref _isPaused, paused ? 1 : 0);
            if (!paused)
            {
                SignalWriter.TryWrite(0);
            }
        }

        public void BeginSync()
        {
            Interlocked.Exchange(ref _isSyncing, 1);
            Volatile.Write(ref _lastError, null);
        }

        public void CompleteSync(string? error)
        {
            Volatile.Write(ref _lastError, error);
            Volatile.Write(ref _lastSyncedAtUtcTicks, DateTime.UtcNow.Ticks);
            Interlocked.Exchange(ref _isSyncing, 0);
        }

        public LiveWorkspaceSyncStatus GetStatus()
        {
            var ticks = Volatile.Read(ref _lastSyncedAtUtcTicks);
            var pending = _dirtyPaths.Count +
                          (Volatile.Read(ref _fullRescanRequested) == 1 ? 1 : 0);
            return new LiveWorkspaceSyncStatus(
                true,
                IsPaused,
                Volatile.Read(ref _isSyncing) == 1,
                ticks == 0 ? null : new DateTimeOffset(ticks, TimeSpan.Zero),
                Volatile.Read(ref _lastError),
                pending);
        }

        public void MarkDirty(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            _dirtyPaths[path] = 0;
            SignalWriter.TryWrite(0);
        }

        public void RequestFullRescan()
        {
            Interlocked.Exchange(ref _fullRescanRequested, 1);
            SignalWriter.TryWrite(0);
        }

        public bool TakeFullRescan() => Interlocked.Exchange(ref _fullRescanRequested, 0) == 1;

        public List<string> DrainDirtyPaths()
        {
            var paths = new List<string>();
            foreach (var path in _dirtyPaths.Keys)
            {
                if (_dirtyPaths.TryRemove(path, out _))
                {
                    paths.Add(path);
                }
            }

            return paths;
        }

        public void Dispose()
        {
            try
            {
                Cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Already disposed.
            }

            foreach (var watcher in Watchers)
            {
                watcher.EnableRaisingEvents = false;
                watcher.Dispose();
            }

            Watchers.Clear();
            Cancellation.Dispose();
        }
    }
}
