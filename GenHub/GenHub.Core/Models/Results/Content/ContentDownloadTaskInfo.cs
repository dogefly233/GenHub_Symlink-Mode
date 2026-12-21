namespace GenHub.Core.Models.Results.Content;

/// <summary>
/// Snapshot of an in-flight content download managed by the download coordinator.
/// </summary>
/// <param name="ContentKey">The coordinator task key.</param>
/// <param name="ContentId">The content identifier, if available.</param>
/// <param name="ProviderName">The provider name, if available.</param>
/// <param name="ContentName">The display name, if available.</param>
/// <param name="ProgressPercentage">The latest progress percentage.</param>
/// <param name="StatusMessage">The latest status message.</param>
public sealed record ContentDownloadTaskInfo(
    string ContentKey,
    string? ContentId,
    string? ProviderName,
    string? ContentName,
    double ProgressPercentage,
    string StatusMessage);
