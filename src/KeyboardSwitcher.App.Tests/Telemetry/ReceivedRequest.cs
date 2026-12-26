using System.Text;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>One export as it came over the network.</summary>
/// <param name="Path">The path, which names the service.</param>
/// <param name="Headers">The headers, one in a line.</param>
/// <param name="Body">The content with the frame of gRPC.</param>
internal sealed record ReceivedRequest(string Path, string Headers, byte[] Body)
{
  // Whether the message is compressed, and its length.
  private const int FrameSize = 5;

  /// <summary>The names and texts can be read in it, because Protobuf writes them as they are.</summary>
  public string Content => Encoding.UTF8.GetString(Body);

  /// <summary>
  /// Decodes the message behind the frame. A compressed one fails: a search for a text would find nothing in it.
  /// </summary>
  public ProtobufMessage Decode()
  {
    Assert.True(Body.Length >= FrameSize && Body[0] == 0, "The request is compressed or has no message.");
    return new(Body.AsMemory(FrameSize));
  }
}
