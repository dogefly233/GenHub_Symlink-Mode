using CommunityToolkit.Mvvm.ComponentModel;

namespace GenHub.Features.Downloads.ViewModels;

/// <summary>
/// A compact row in the active download tasks panel.
/// </summary>
public sealed partial class DownloadTaskItemViewModel : ObservableObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DownloadTaskItemViewModel"/> class.
    /// </summary>
    /// <param name="contentKey">The coordinator task key.</param>
    /// <param name="contentName">The display name.</param>
    /// <param name="providerName">The provider name.</param>
    public DownloadTaskItemViewModel(string contentKey, string? contentName, string? providerName)
    {
        ContentKey = contentKey;
        DisplayName = string.IsNullOrWhiteSpace(contentName) ? contentKey : contentName;
        ProviderName = providerName ?? string.Empty;
    }

    /// <summary>Gets the coordinator task key.</summary>
    public string ContentKey { get; }

    /// <summary>Gets the display name.</summary>
    public string DisplayName { get; }

    /// <summary>Gets the provider name.</summary>
    public string ProviderName { get; }

    /// <summary>Gets or sets the latest progress percentage.</summary>
    [ObservableProperty]
    private double _progressPercentage;

    /// <summary>Gets or sets the latest status message.</summary>
    [ObservableProperty]
    private string _statusMessage = string.Empty;
}
