using System.Globalization;
using System.IO;
using System.Text;
using KeyboardSwitcher.Core.Settings;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.File;

namespace KeyboardSwitcher.App.Logging;

/// <summary>Writes the entries to daily files (LOG-2, LOG-4).</summary>
/// <remarks>
/// The file sink of Serilog writes one file. Its own daily files are not used: their date has no hyphens, and their size
/// and retention cannot change while the program runs. The sink is opened as an audit sink, because only that one
/// reports a failure to the caller.
/// </remarks>
/// <param name="folder">The folder of the files. It is created with the first entry.</param>
internal sealed class LogFolder(string folder) : ILogTarget
{
  /// <summary>An error that repeats without an end must not fill the disk.</summary>
  public const int MaxPartsPerDay = 10;

  private const string EntryProperty = "Entry";
  private const string Template =
    "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {" + EntryProperty + ":l}{NewLine}";

  // Everything of the template except the entry itself.
  private const int PrefixLength = 40;

  private readonly OpenedFile _file = new();
  private Serilog.Core.Logger? _logger;
  private DateOnly _day;

  public bool TryWrite(DateTimeOffset time, LogLevel level, string text, LogSettings settings) =>
    TryWrite(time, level, text, settings.FileSizeLimitMegabytes * 1024L * 1024L);

  /// <summary>Writes one entry.</summary>
  /// <param name="time">The local time of the entry. It decides about the file.</param>
  /// <param name="level">The level.</param>
  /// <param name="text">The entry.</param>
  /// <param name="sizeLimit">The maximum size of a file in bytes. Only a single entry that is larger exceeds it.</param>
  /// <returns>False if the entry is lost.</returns>
  public bool TryWrite(DateTimeOffset time, LogLevel level, string text, long sizeLimit)
  {
    try
    {
      var day = DateOnly.FromDateTime(time.DateTime);
      var size = PrefixLength + Encoding.UTF8.GetByteCount(text);
      if (_logger is not null && (day != _day || !HasRoom(_file.Length, size, sizeLimit)))
      {
        Close();
      }

      _logger ??= Open(day, size, sizeLimit);
      if (_logger is null)
      {
        return false;
      }

      _day = day;
      _logger.Write(new LogEvent(
        time,
        ToSerilog(level),
        exception: null,
        MessageTemplate.Empty,
        [new LogEventProperty(EntryProperty, new ScalarValue(text))]));
      return true;
    }
    catch (Exception)
    {
      // No write access, a full disk or a locked file. The log must never stop the program, so any failure only costs
      // the entry. A new file is opened for the next one, because the state of this one is unknown.
      Close();
      return false;
    }
  }

  public void DeleteOld(DateOnly today, LogSettings settings)
  {
    try
    {
      if (!Directory.Exists(folder))
      {
        return;
      }

      foreach (var name in FindFiles().Where(name => name.Day.AddDays(settings.DaysToKeep) < today))
      {
        TryDelete(name);
      }
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      // The next day tries it again.
    }
  }

  public void Close()
  {
    try
    {
      _logger?.Dispose();
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      // The rest of an entry that did not fit on the disk. It is already counted as lost.
    }

    _logger = null;
  }

  private static bool HasRoom(long length, int size, long sizeLimit) => length == 0 || length + size <= sizeLimit;

  private static LogEventLevel ToSerilog(LogLevel level) => level switch
  {
    LogLevel.Critical or LogLevel.Error => LogEventLevel.Error,
    LogLevel.Warning => LogEventLevel.Warning,
    _ => LogEventLevel.Information,
  };

  private Serilog.Core.Logger? Open(DateOnly day, int size, long sizeLimit)
  {
    Directory.CreateDirectory(folder);
    var part = FindFiles().Where(name => name.Day == day).Select(name => name.Part).DefaultIfEmpty(1).Max();
    var last = new FileInfo(PathOf(new LogFileName(day, part)));
    if (last.Exists && !HasRoom(last.Length, size, sizeLimit))
    {
      part++;
    }

    return part > MaxPartsPerDay
      ? null
      : new LoggerConfiguration()
        .AuditTo.File(
          PathOf(new LogFileName(day, part)),
          outputTemplate: Template,
          formatProvider: CultureInfo.InvariantCulture,
          hooks: _file)
        .CreateLogger();
  }

  private IEnumerable<LogFileName> FindFiles()
  {
    foreach (var path in Directory.GetFiles(folder, LogFileName.Pattern))
    {
      if (LogFileName.TryParse(Path.GetFileName(path), out var name))
      {
        yield return name;
      }
    }
  }

  private void TryDelete(LogFileName name)
  {
    try
    {
      File.Delete(PathOf(name));
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      // Another program has it open. The next day tries it again.
    }
  }

  private string PathOf(LogFileName name) => Path.Combine(folder, name.ToString());

  /// <summary>Tells the size of the open file without a question to the disk.</summary>
  private sealed class OpenedFile : FileLifecycleHooks
  {
    private Stream? _stream;

    public long Length => _stream?.Length ?? 0;

    public override Stream OnFileOpened(Stream underlyingStream, Encoding encoding) => _stream = underlyingStream;
  }
}
