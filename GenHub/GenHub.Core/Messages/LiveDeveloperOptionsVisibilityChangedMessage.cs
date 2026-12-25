namespace GenHub.Core.Messages;

/// <summary>
/// Broadcast when the user toggles whether Live developer options are shown in the UI.
/// </summary>
/// <param name="isVisible">Whether Live developer options should be visible.</param>
public sealed record LiveDeveloperOptionsVisibilityChangedMessage(bool isVisible);
