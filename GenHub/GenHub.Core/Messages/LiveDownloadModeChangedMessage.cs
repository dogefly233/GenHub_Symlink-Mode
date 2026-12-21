namespace GenHub.Core.Messages;

/// <summary>
/// Broadcast when the persistent GenLauncher Live download mode is toggled.
/// </summary>
/// <param name="isEnabled">The new mode value.</param>
public sealed record LiveDownloadModeChangedMessage(bool isEnabled);
