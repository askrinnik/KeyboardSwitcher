using System.Security.Cryptography;

namespace KeyboardSwitcher.DictionaryBuilder.Tests;

public sealed class SourceCacheTests : IDisposable
{
  private static readonly byte[] Content = "content"u8.ToArray();

  private readonly string _folder = Directory.CreateTempSubdirectory("KeyboardSwitcher.Tests").FullName;

  public void Dispose() => Directory.Delete(_folder, recursive: true);

  [Fact]
  [Trait("Requirement", "AL-7")]
  public async Task GetAsync_SecondCall_UsesTheCachedFile()
  {
    var downloads = 0;
    var cache = new SourceCache(_folder, _ =>
    {
      downloads++;
      return Task.FromResult(Content);
    });

    var path = await cache.GetAsync(SourceOf(Content));
    await cache.GetAsync(SourceOf(Content));

    Assert.Equal(Content, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
    Assert.Equal(1, downloads);
  }

  [Fact]
  [Trait("Requirement", "AL-7")]
  public async Task GetAsync_DamagedCachedFile_DownloadsAgain()
  {
    await File.WriteAllTextAsync(Path.Combine(_folder, "source.txt"), "damaged", TestContext.Current.CancellationToken);

    var path = await new SourceCache(_folder, _ => Task.FromResult(Content)).GetAsync(SourceOf(Content));

    Assert.Equal(Content, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
  }

  [Fact]
  [Trait("Requirement", "AL-7")]
  public async Task GetAsync_UnexpectedContent_ThrowsAndWritesNothing()
  {
    var cache = new SourceCache(_folder, _ => Task.FromResult("changed"u8.ToArray()));

    await Assert.ThrowsAsync<InvalidDataException>(() => cache.GetAsync(SourceOf(Content)));

    Assert.Empty(Directory.EnumerateFiles(_folder));
  }

  private static SourceFile SourceOf(byte[] content) =>
    new("source.txt", new Uri("https://example.test/source.txt"), Convert.ToHexString(SHA256.HashData(content)));
}
