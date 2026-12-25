using GenHub.Core.Constants;

namespace GenHub.Tests.Core.Constants;

/// <summary>
/// Tests for <see cref="MapEditorConstants"/>.
/// </summary>
public class MapEditorConstantsTests
{
    /// <summary>
    /// Verifies executable normalization, suffix completion and file-name-only handling.
    /// </summary>
    /// <param name="value">The configured value.</param>
    /// <param name="expected">The expected normalized executable.</param>
    [Theory]
    [InlineData(null, "WorldBuilder.exe")]
    [InlineData("", "WorldBuilder.exe")]
    [InlineData("WorldBuilderZH", "WorldBuilderZH.exe")]
    [InlineData("WorldBuilderZH.exe", "WorldBuilderZH.exe")]
    [InlineData("  MyEditor.EXE  ", "MyEditor.EXE")]
    [InlineData(@"C:\Tools\MyEditor", "MyEditor.exe")]
    public void NormalizeExecutable_AddsExeSuffixAndKeepsOnlyFileName(string? value, string expected)
    {
        Assert.Equal(expected, MapEditorConstants.NormalizeExecutable(value));
    }
}
