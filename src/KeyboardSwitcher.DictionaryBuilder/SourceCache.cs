using System.Security.Cryptography;

namespace KeyboardSwitcher.DictionaryBuilder;

/// <summary>Keeps the downloaded sources in a folder outside the repository. Later runs need no network.</summary>
internal sealed class SourceCache(string folder, Func<Uri, Task<byte[]>> download)
{
  /// <summary>Returns the path of a file with the expected content.</summary>
  /// <exception cref="InvalidDataException">The download has other content than expected.</exception>
  public async Task<string> GetAsync(SourceFile source)
  {
    var path = Path.Combine(folder, source.Name);
    if (File.Exists(path) && HasExpectedHash(await File.ReadAllBytesAsync(path), source))
    {
      return path;
    }

    var content = await download(source.Url);
    if (!HasExpectedHash(content, source))
    {
      throw new InvalidDataException($"The SHA-256 of {source.Url} is not the expected one.");
    }

    Directory.CreateDirectory(folder);
    await File.WriteAllBytesAsync(path, content);

    return path;
  }

  private static bool HasExpectedHash(byte[] content, SourceFile source) =>
    string.Equals(Convert.ToHexString(SHA256.HashData(content)), source.Sha256, StringComparison.OrdinalIgnoreCase);
}
