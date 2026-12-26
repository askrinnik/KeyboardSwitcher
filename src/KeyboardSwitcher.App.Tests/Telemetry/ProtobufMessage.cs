using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace KeyboardSwitcher.App.Tests.Telemetry;

/// <summary>
/// Reads the fields of a Protobuf message by their numbers. The tests need a few fields of OTLP, so this replaces a
/// package and generated code.
/// </summary>
internal sealed class ProtobufMessage
{
  private const int Varint = 0;
  private const int Fixed64 = 1;
  private const int Block = 2;
  private const int Fixed32 = 5;

  private readonly List<(int Field, ulong Number, ReadOnlyMemory<byte> Block)> _fields = [];

  public ProtobufMessage(ReadOnlyMemory<byte> data)
  {
    var place = 0;
    while (place < data.Length)
    {
      var tag = ReadVarint(data.Span, ref place);
      var field = (int)(tag >> 3);
      switch ((int)(tag & 7))
      {
        case Varint:
          _fields.Add((field, ReadVarint(data.Span, ref place), default));
          break;
        case Fixed64:
          _fields.Add((field, BinaryPrimitives.ReadUInt64LittleEndian(data.Span[place..]), default));
          place += 8;
          break;
        case Block:
          var length = (int)ReadVarint(data.Span, ref place);
          _fields.Add((field, 0, data.Slice(place, length)));
          place += length;
          break;
        case Fixed32:
          _fields.Add((field, BinaryPrimitives.ReadUInt32LittleEndian(data.Span[place..]), default));
          place += 4;
          break;
        default:
          throw new InvalidDataException("The data is no Protobuf message.");
      }
    }
  }

  /// <summary>Whether the message has the field. Protobuf leaves most fields with the value 0 out.</summary>
  public bool Has(int field) => _fields.Exists(item => item.Field == field);

  /// <summary>Returns all messages at a path of field numbers.</summary>
  public IEnumerable<ProtobufMessage> Find(params int[] path) => path is [var field, .. var rest]
    ? _fields.Where(item => item.Field == field).SelectMany(item => new ProtobufMessage(item.Block).Find(rest))
    : [this];

  public string Text(int field) => Encoding.UTF8.GetString(BlockOf(field).Span);

  public long Number(int field) => (long)_fields.Find(item => item.Field == field).Number;

  public double Double(int field) => BitConverter.Int64BitsToDouble(Number(field));

  /// <summary>Returns a list of numbers that have 8 bytes each.</summary>
  public T[] List<T>(int field)
    where T : unmanaged => MemoryMarshal.Cast<byte, T>(BlockOf(field).Span).ToArray();

  private static ulong ReadVarint(ReadOnlySpan<byte> data, ref int place)
  {
    ulong value = 0;
    for (var shift = 0; ; shift += 7)
    {
      var next = data[place++];
      value |= (ulong)(next & 0x7F) << shift;
      if ((next & 0x80) == 0)
      {
        return value;
      }
    }
  }

  private ReadOnlyMemory<byte> BlockOf(int field) => _fields.Find(item => item.Field == field).Block;
}
