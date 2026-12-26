using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;

namespace KeyboardSwitcher.IntegrationTests.Running;

/// <summary>
/// The managed memory of another .NET process after a full collection. The diagnostic port that every .NET process has
/// collects and measures, so the program needs no command for the tests.
/// </summary>
/// <remarks>
/// <code>
/// pipe dotnet-diagnostic-{pid} &lt;-- start a session with the keyword "collect" --&gt; the runtime collects
///                              --&gt; events in the format "Nettrace" --&gt; GCHeapStats: what survived in each generation
/// </code>
/// Both formats are described in the repository dotnet/diagnostics, in documentation/design-docs/ipc-protocol.md, and in
/// microsoft/perfview, in EventPipeFormat.md. This class reads only what the measurement needs.
/// </remarks>
internal static class ManagedHeap
{
  private const string RuntimeProvider = "Microsoft-Windows-DotNETRuntime";

  // The set of commands for event sessions, and the commands in it.
  private const byte SessionCommands = 2;
  private const byte StopSession = 1;
  private const byte StartSession = 3;
  private const int HeaderSize = 20;

  // Information about collections, and the collection at the start of the session.
  private const ulong Keywords = 0x1 | 0x800000;
  private const int Informational = 4;
  private const int HeapStatistics = 4;

  /// <summary>The runtime does not tell when it has written the events of the collection.</summary>
  private static readonly TimeSpan SessionTime = TimeSpan.FromSeconds(1);

  private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

  /// <summary>Collects twice, because finalizers can release more, and returns the bytes that survived.</summary>
  public static long Collect(Process process)
  {
    CollectOnce(process);
    return CollectOnce(process);
  }

  private static long CollectOnce(Process process)
  {
    using var events = Connect(process);
    var session = Send(events, StartSession, writer =>
    {
      // The size of the buffer in megabytes, the format Nettrace, no names of methods, and one provider.
      writer.Write(16);
      writer.Write(1);
      writer.Write(false);
      writer.Write(1);
      writer.Write(Keywords);
      writer.Write(Informational);
      writer.Write(RuntimeProvider.Length + 1);
      writer.Write(Encoding.Unicode.GetBytes(RuntimeProvider + '\0'));
      writer.Write(0);
    });

    // The pipe has to be read all the time, otherwise the runtime waits.
    using var trace = new MemoryStream();
    var copy = events.CopyToAsync(trace);
    Thread.Sleep(SessionTime);
    using (var stop = Connect(process))
    {
      Send(stop, StopSession, writer => writer.Write(session));
    }

    Assert.True(copy.Wait(Patience), "The runtime does not end the event session.");
    var survivors = ReadSurvivors(trace.ToArray());
    Assert.True(survivors.Count > 0, "The runtime did not tell about a collection.");

    // Small collections can happen in the same second. Only the full one looks at everything.
    return survivors.Max();
  }

  private static NamedPipeClientStream Connect(Process process)
  {
    var pipe = new NamedPipeClientStream(
      ".", $"dotnet-diagnostic-{process.Id}", PipeDirection.InOut, PipeOptions.Asynchronous);
    pipe.Connect(Patience);
    return pipe;
  }

  /// <summary>Sends a command and returns the number of the session from the answer.</summary>
  private static ulong Send(Stream pipe, byte command, Action<BinaryWriter> writeContent)
  {
    using var content = new MemoryStream();
    using var writer = new BinaryWriter(content);
    writeContent(writer);

    using var message = new MemoryStream();
    using var header = new BinaryWriter(message);
    header.Write("DOTNET_IPC_V1\0"u8);
    header.Write((ushort)(HeaderSize + content.Length));
    header.Write(SessionCommands);
    header.Write(command);
    header.Write((ushort)0);
    header.Write(content.ToArray());
    pipe.Write(message.ToArray());

    Span<byte> answer = stackalloc byte[HeaderSize + sizeof(ulong)];
    pipe.ReadExactly(answer[..HeaderSize]);
    Assert.True(answer[17] == 0, "The runtime refused the event session.");
    pipe.ReadExactly(answer[HeaderSize..]);
    return BinaryPrimitives.ReadUInt64LittleEndian(answer[HeaderSize..]);
  }

  /// <summary>Returns the bytes that survived each collection.</summary>
  private static List<long> ReadSurvivors(byte[] trace)
  {
    const byte Null = 1;
    var survivors = new List<long>();
    var kinds = new HashSet<uint>();
    var reader = new Reader(trace) { Position = "Nettrace".Length };
    reader.Skip(reader.ReadInt32());

    // Each object has the tags "begin", "begin" and "null", two versions, its name, "end", its content and "end".
    while (reader.ReadByte() != Null)
    {
      reader.Skip(2 + (2 * sizeof(int)));
      var name = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
      reader.Skip(1);
      if (name == "Trace")
      {
        reader.Skip(48);
      }
      else
      {
        var size = reader.ReadInt32();
        reader.Position = (reader.Position + 3) & ~3;
        var block = reader.ReadBytes(size);
        if (name is "MetadataBlock" or "EventBlock")
        {
          ReadEvents(block, name == "MetadataBlock", kinds, survivors);
        }
      }

      reader.Skip(1);
    }

    return survivors;
  }

  private static void ReadEvents(ReadOnlySpan<byte> block, bool isMetadata, HashSet<uint> kinds, List<long> survivors)
  {
    var reader = new Reader(block);
    var headerSize = reader.ReadInt16();
    Assert.True((reader.ReadInt16() & 1) != 0, "The runtime writes the events in another format.");
    reader.Position = headerSize;

    // A header has only the values that differ from the event before.
    uint kind = 0;
    var size = 0;
    while (!reader.IsAtEnd)
    {
      var changed = reader.ReadByte();
      if ((changed & 1) != 0)
      {
        kind = (uint)reader.ReadNumber();
      }

      if ((changed & 2) != 0)
      {
        // The sequence number, the thread that wrote it and the processor.
        reader.ReadNumber();
        reader.ReadNumber();
        reader.ReadNumber();
      }

      if ((changed & 4) != 0)
      {
        reader.ReadNumber();
      }

      if ((changed & 8) != 0)
      {
        reader.ReadNumber();
      }

      // The time, and two activities.
      reader.ReadNumber();
      reader.Skip(((changed & 16) != 0 ? 16 : 0) + ((changed & 32) != 0 ? 16 : 0));
      if ((changed & 128) != 0)
      {
        size = (int)reader.ReadNumber();
      }

      var content = new Reader(reader.ReadBytes(size));
      if (isMetadata)
      {
        var id = (uint)content.ReadInt32();
        if (content.ReadText() == RuntimeProvider && content.ReadInt32() == HeapStatistics)
        {
          kinds.Add(id);
        }
      }
      else if (kinds.Contains(kind))
      {
        survivors.Add(ReadSurvivors(content));
      }
    }
  }

  /// <summary>Reads the version 2 of the event GCHeapStats.</summary>
  private static long ReadSurvivors(Reader content)
  {
    // The size and the survivors of the generations 0, 1, 2 and of the large objects. Then the finalizers, three counts
    // and the number of the runtime, and at the end the pinned objects.
    long sum = 0;
    for (var generation = 0; generation < 4; generation++)
    {
      content.Skip(sizeof(long));
      sum += content.ReadInt64();
    }

    content.Skip((2 * sizeof(long)) + (3 * sizeof(int)) + sizeof(short) + sizeof(long));
    return sum + content.ReadInt64();
  }

  private ref struct Reader(ReadOnlySpan<byte> data)
  {
    private readonly ReadOnlySpan<byte> _data = data;

    public int Position { get; set; }

    public readonly bool IsAtEnd => Position >= _data.Length;

    public void Skip(int count) => Position += count;

    public ReadOnlySpan<byte> ReadBytes(int count)
    {
      Position += count;
      return _data[(Position - count)..Position];
    }

    public byte ReadByte() => ReadBytes(1)[0];

    public short ReadInt16() => BinaryPrimitives.ReadInt16LittleEndian(ReadBytes(sizeof(short)));

    public int ReadInt32() => BinaryPrimitives.ReadInt32LittleEndian(ReadBytes(sizeof(int)));

    public long ReadInt64() => BinaryPrimitives.ReadInt64LittleEndian(ReadBytes(sizeof(long)));

    /// <summary>Reads a number with seven bits in each byte. The highest bit tells that another byte follows.</summary>
    public ulong ReadNumber()
    {
      ulong number = 0;
      byte part;
      var shift = 0;
      do
      {
        part = ReadByte();
        number |= (ulong)(part & 0x7F) << shift;
        shift += 7;
      }
      while ((part & 0x80) != 0);

      return number;
    }

    /// <summary>Reads UTF-16 until a null character.</summary>
    public string ReadText()
    {
      var text = new StringBuilder();
      while (ReadInt16() is var character and not 0)
      {
        text.Append((char)character);
      }

      return text.ToString();
    }
  }
}
