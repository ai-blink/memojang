namespace Memojang.Tests;

using System.Windows.Documents;
using Memojang.App;
using Memojang.App.Shell;
using static MainWindowDocumentTests;

public class MarkdownPreviewSafetyTests
{
    [Theory]
    [InlineData("%00")]
    [InlineData("broken.png")]
    [InlineData("broken.gif")]
    [InlineData("broken.jpg")]
    [InlineData("broken.ico")]
    [InlineData("empty.png")]
    [InlineData("file:///%00")]
    [InlineData("C:\\a|b?.png")]
    public void UnusableImage_ShowsPlaceholderInsteadOfThrowing(string source) => WindowTestHost.Run(directory =>
    {
        // Valid signatures followed by garbage reach the decoder, which reports damage with several exception types.
        File.WriteAllBytes(Path.Combine(directory, "broken.png"), [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 1, 2, 3]);
        File.WriteAllBytes(Path.Combine(directory, "broken.gif"), [.. "GIF89a"u8, 1, 0, 1, 0, 0x80, 0, 0, 1]);
        File.WriteAllBytes(Path.Combine(directory, "broken.jpg"), [0xFF, 0xD8, 0xFF, 0xE0, 0, 16, .. "JFIF"u8, 0, 1]);
        File.WriteAllBytes(Path.Combine(directory, "broken.ico"), [0, 0, 1, 0, 1, 0, 16, 16, 0, 0, 1, 0, 32, 0, 255, 255, 255, 127, 22, 0, 0, 0]);
        File.WriteAllBytes(Path.Combine(directory, "empty.png"), []);

        FlowDocument document = MarkdownPreviewDocumentFactory.Create($"before\n\n![x]({source})\n\nafter", Path.Combine(directory, "a.md"));

        Assert.Equal(3, document.Blocks.Count);
        return Task.CompletedTask;
    });

    [Fact]
    public void PreviewFailure_FallsBackToPlainText() => WindowTestHost.Run(directory =>
    {
        FlowDocument document = MainWindow.CreatePreviewOrPlainText(
            "text *kept*",
            documentPath: null,
            create: (_, _) => throw new InvalidOperationException("preview bug"));

        Assert.Equal("text *kept*", new TextRange(document.ContentStart, document.ContentEnd).Text.TrimEnd());
        return Task.CompletedTask;
    });
}
