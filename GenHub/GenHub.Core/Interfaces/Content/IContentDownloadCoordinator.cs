using GenHub.Core.Models.Content;
using GenHub.Core.Models.Manifest;
using GenHub.Core.Models.Results;
using GenHub.Core.Models.Results.Content;

namespace GenHub.Core.Interfaces.Content;

/// <summary>
/// Orchestrates the high-level download flow, including acquisition, state updates, and notifications.
/// </summary>
public interface IContentDownloadCoordinator
{
    /// <summary>
    /// Gets a value indicating whether any download is currently in flight.
    /// </summary>
    bool HasActiveDownloads { get; }

    /// <summary>
    /// Downloads content, updates state, and shows notifications.
    /// The coordinator owns the full notification lifecycle for the download: pinned start
    /// toast, live progress updates, and exactly one terminal toast. Callers must not show
    /// their own terminal toasts for the same download.
    /// </summary>
    /// <param name="searchResult">The content search result to download.</param>
    /// <param name="progress">Progress reporter.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="suppressNotifications">When true, no toasts are shown. Use only when the caller aggregates several member downloads behind a single notification.</param>
    /// <returns>The acquired manifest if successful.</returns>
    Task<OperationResult<ContentManifest>> DownloadContentAsync(
        ContentSearchResult searchResult,
        IProgress<ContentAcquisitionProgress>? progress = null,
        CancellationToken cancellationToken = default,
        bool suppressNotifications = false);

    /// <summary>
    /// Checks whether content is currently being downloaded.
    /// </summary>
    /// <param name="searchResult">The content search result to check.</param>
    /// <returns>True if a download is in-flight; otherwise false.</returns>
    bool IsDownloading(ContentSearchResult searchResult);

    /// <summary>
    /// Attempts to retrieve current progress for an in-flight download.
    /// </summary>
    /// <param name="searchResult">The content search result.</param>
    /// <param name="progressPercentage">The reported progress percentage (0-100).</param>
    /// <param name="statusMessage">The reported status message.</param>
    /// <returns>True if an in-flight download exists; otherwise false.</returns>
    bool TryGetDownloadProgress(ContentSearchResult searchResult, out double progressPercentage, out string statusMessage);

    /// <summary>
    /// Gets snapshots of all currently in-flight downloads.
    /// </summary>
    /// <returns>A snapshot list of active download tasks.</returns>
    IReadOnlyList<ContentDownloadTaskInfo> GetActiveDownloads();

    /// <summary>
    /// Requests cancellation of an in-flight download by its coordinator task key.
    /// </summary>
    /// <param name="contentKey">The key returned by the started-download message or active-download snapshot.</param>
    /// <returns>True when an active task was found and cancellation was requested.</returns>
    bool CancelDownload(string contentKey);

    /// <summary>
    /// Registers an external download task (for example a direct Live download) so the task
    /// center can request its cancellation through the same path.
    /// </summary>
    /// <param name="contentKey">A unique task key.</param>
    /// <param name="cancel">Callback that cancels the external task.</param>
    /// <param name="resume">Optional callback that restarts the external task after a pause.</param>
    /// <param name="discard">Optional callback that deletes orphaned state when a paused task is cancelled.</param>
    /// <returns>True when the task key was registered.</returns>
    bool TryRegisterExternalDownload(string contentKey, Action cancel, Action? resume = null, Action? discard = null);

    /// <summary>
    /// Removes a previously registered external download task.
    /// </summary>
    /// <param name="contentKey">The task key supplied to <see cref="TryRegisterExternalDownload"/>.</param>
    void UnregisterExternalDownload(string contentKey);

    /// <summary>
    /// Pauses a coordinator-managed download by cancelling its current transfer while keeping
    /// enough state to start it again on resume.
    /// </summary>
    /// <param name="contentKey">The coordinator task key.</param>
    /// <returns>True when the task was paused.</returns>
    bool PauseDownload(string contentKey);

    /// <summary>
    /// Resumes a paused download. Providers without resumable staging restart the transfer.
    /// </summary>
    /// <param name="contentKey">The coordinator task key.</param>
    /// <returns>True when a paused task was found and restarted.</returns>
    bool ResumePausedDownload(string contentKey);

    /// <summary>
    /// Checks whether the task can currently be paused.
    /// </summary>
    /// <param name="contentKey">The task key.</param>
    /// <returns>True when the task supports pause/resume.</returns>
    bool CanPauseDownload(string contentKey);

    /// <summary>
    /// Checks whether the task is currently paused and waiting to be resumed.
    /// </summary>
    /// <param name="contentKey">The task key.</param>
    /// <returns>True when the task has paused state.</returns>
    bool IsPausedDownload(string contentKey);
}
