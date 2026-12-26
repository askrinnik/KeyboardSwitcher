using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace KeyboardSwitcher.App.Logging;

/// <summary>
/// What the log may know about an error: types, error numbers and stacks, also of the inner errors. Messages are left
/// out, because they can contain typed text or paths (SEC-3). Of a source file only the name is kept.
/// </summary>
internal sealed class ErrorDetails
{
  private const int MaxErrors = 10;

  private readonly string _text;

  private ErrorDetails(string text) => _text = text;

  /// <summary>Describes an error of which only the type is known.</summary>
  public static ErrorDetails Of(Type? type) => new(type?.ToString() ?? "no exception");

  public static ErrorDetails Of(Exception exception)
  {
    var text = new StringBuilder();
    var waiting = new Stack<Exception>([exception]);
    for (var count = 0; count < MaxErrors && waiting.TryPop(out var error); count++)
    {
      if (count > 0)
      {
        text.AppendLine().Append(" ---> ");
      }

      text.Append(CultureInfo.InvariantCulture, $"{error.GetType()} (0x{error.HResult:X8})");
      foreach (var frame in new StackTrace(error, fNeedFileInfo: true).GetFrames())
      {
        Append(text, frame);
      }

      IEnumerable<Exception> inner = error is AggregateException aggregate
        ? aggregate.InnerExceptions
        : error.InnerException is { } single ? [single] : [];
      foreach (var next in inner.Reverse())
      {
        waiting.Push(next);
      }
    }

    return new(text.ToString());
  }

  public override string ToString() => _text;

  private static void Append(StringBuilder text, StackFrame frame)
  {
    var method = DiagnosticMethodInfo.Create(frame);
    text.AppendLine().Append("   at ").Append(method is null ? "?" : $"{method.DeclaringTypeName}.{method.Name}");
    if (Path.GetFileName(frame.GetFileName()) is { Length: > 0 } file)
    {
      text.Append(CultureInfo.InvariantCulture, $" in {file}:{frame.GetFileLineNumber()}");
    }
  }
}
