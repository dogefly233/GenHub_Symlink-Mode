namespace GenHub.Features.GameProfiles.ViewModels;

/// <summary>
/// A display row for an enabled content item on the profile home page.
/// </summary>
/// <param name="Name">The content display name.</param>
/// <param name="Kind">The localized content kind.</param>
public sealed record EnabledContentInfo(string Name, string Kind);
