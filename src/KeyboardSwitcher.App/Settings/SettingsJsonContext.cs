using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Settings;

/// <summary>The generated code that reads and writes the settings file without reflection, so that trimming is possible.</summary>
[JsonSerializable(typeof(SettingsDocument))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext
{
  /// <summary>The context with the format of the file: readable for people, enumerations as names.</summary>
  public static SettingsJsonContext Instance { get; } = new(new JsonSerializerOptions
  {
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    WriteIndented = true,

    // The default encoder protects HTML pages and would write "Ctrl\u002BPause" and escaped Cyrillic letters.
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    Converters =
    {
      CreateEnumConverter<ApplicationMode>(),
      CreateEnumConverter<InterfaceLanguage>(),
      CreateEnumConverter<LayoutSwitchMethod>(),
      CreateEnumConverter<LogSeverity>(),
      CreateEnumConverter<TextInputMethod>(),
      CreateEnumConverter<WordRuleAction>(),
      CreateEnumConverter<WordRuleMatch>(),
    },
  });

  private static JsonStringEnumConverter<T> CreateEnumConverter<T>()
    where T : struct, Enum => new(JsonNamingPolicy.CamelCase, allowIntegerValues: false);
}
