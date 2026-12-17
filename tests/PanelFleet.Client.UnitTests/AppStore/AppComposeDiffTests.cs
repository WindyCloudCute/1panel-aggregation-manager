using PanelFleet.Application.AppStore;

namespace PanelFleet.Client.UnitTests.AppStore;

public sealed class AppComposeDiffTests {
    [Fact]
    public void Compare_IgnoresLineEndingAndTrailingNewlineOnly() {
        var diff = AppComposeDiff.Compare("services:\r\n  app:\r\n    image: old\r\n", "services:\n  app:\n    image: old");

        Assert.False(diff.HasChanges);
        Assert.Equal(3, diff.Lines.Count);
        Assert.All(diff.Lines, line => Assert.Equal(AppComposeDiffLineKind.Unchanged, line.Kind));
    }

    [Fact]
    public void Compare_ReportsAddedAndRemovedLines_WhileKeepingCommonContext() {
        var oldCompose = """
            services:
              app:
                image: old:1
                restart: unless-stopped
                environment:
                  MODE: old
            """;
        var newCompose = """
            services:
              app:
                image: new:1
                restart: unless-stopped
                environment:
                  MODE: new
                  EXTRA: enabled
            """;

        var diff = AppComposeDiff.Compare(oldCompose, newCompose);

        Assert.True(diff.HasChanges);
        Assert.Equal(2, diff.RemovedCount);
        Assert.Equal(3, diff.AddedCount);
        Assert.Contains(diff.Lines, line => line is { Kind: AppComposeDiffLineKind.Unchanged, OldText: "    restart: unless-stopped" });
        Assert.Contains(diff.Lines, line => line is { Kind: AppComposeDiffLineKind.Removed, OldText: "      MODE: old", NewText: null });
        Assert.Contains(diff.Lines, line => line is { Kind: AppComposeDiffLineKind.Added, OldText: null, NewText: "      EXTRA: enabled" });
    }

    [Fact]
    public void Compare_EmptyAndMissingCompose_AreRepresentedAsWholeSideChange() {
        Assert.Empty(AppComposeDiff.Compare(null, null).Lines);
        var added = AppComposeDiff.Compare("", "services:\n  app:\n");
        Assert.Equal(2, added.AddedCount);
        Assert.Equal(0, added.RemovedCount);
        var removed = AppComposeDiff.Compare("services:\n  app:\n", null);
        Assert.Equal(2, removed.RemovedCount);
        Assert.Equal(0, removed.AddedCount);
    }

    [Fact]
    public void Compare_PreservesIndentAndWhitespaceDifferences() {
        var diff = AppComposeDiff.Compare("  image: old", "    image: old");

        Assert.True(diff.HasChanges);
        Assert.Equal(1, diff.RemovedCount);
        Assert.Equal(1, diff.AddedCount);
    }

    [Fact]
    public void Compare_VeryLargeInputsFallBackToWholeBlockWithoutThrowing() {
        const int lineCount = 2001;
        var oldCompose = string.Join('\n', Enumerable.Range(0, lineCount).Select(index => $"old-{index}"));
        var newCompose = string.Join('\n', Enumerable.Range(0, lineCount).Select(index => $"new-{index}"));

        var diff = AppComposeDiff.Compare(oldCompose, newCompose);

        Assert.Equal(lineCount, diff.RemovedCount);
        Assert.Equal(lineCount, diff.AddedCount);
    }
}
