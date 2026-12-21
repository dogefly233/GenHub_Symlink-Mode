using System;

namespace GenHub.Core.Models.Workspace;

/// <summary>
/// Reports the current watcher state for a live workspace.
/// </summary>
/// <param name="IsAttached">Whether a watcher session exists for the workspace.</param>
/// <param name="IsPaused">Whether automatic reconciliation is paused.</param>
/// <param name="IsSyncing">Whether a reconciliation is currently running.</param>
/// <param name="LastSyncedAtUtc">The last completed reconciliation time in UTC.</param>
/// <param name="LastError">The last reconciliation error, if any.</param>
/// <param name="PendingChangeCount">The number of watcher paths waiting to be reconciled.</param>
public sealed record LiveWorkspaceSyncStatus(
    bool IsAttached,
    bool IsPaused,
    bool IsSyncing,
    DateTimeOffset? LastSyncedAtUtc,
    string? LastError,
    int PendingChangeCount);
