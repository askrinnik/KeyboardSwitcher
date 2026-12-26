using System.ComponentModel;
using KeyboardSwitcher.App.SettingsPages;
using KeyboardSwitcher.App.Tests.Logging;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.SettingsPages;

public sealed class DiagnosticsSectionTests : IDisposable
{
  private readonly LogDirectory _directory = new();
  private readonly SettingsDesk _desk = new();
  private readonly List<string> _opened = [];
  private readonly List<Exception> _errors = [];
  private readonly DiagnosticsSection _section;
  private Exception? _openError;

  public DiagnosticsSectionTests()
  {
    _section = new(
      _desk.Changes,
      _directory.LogFolder,
      folder =>
      {
        _opened.Add(folder);
        if (_openError is not null)
        {
          throw _openError;
        }
      },
      _errors.Add);
    _desk.Changes.Changed += (_, _) => _section.Refresh();
  }

  public void Dispose() => _directory.Dispose();

  [Fact]
  [Trait("Requirement", "LOG-1")]
  [Trait("Requirement", "LOG-3")]
  [Trait("Requirement", "LOG-4")]
  [Trait("Requirement", "FR-84")]
  public async Task Log_EachControl_ChangesItsSetting()
  {
    Assert.Equal(
      (true, "Everything", "14", "10"),
      (_section.IsLogOn, _section.Level?.Name, _section.Days?.Name, _section.Size?.Name));
    Assert.Contains("larger", _section.Level?.Hint, StringComparison.Ordinal);

    _section.IsLogOn = false;
    _section.Level = _section.Levels[0];
    _section.Days = _section.DayChoices[^1];
    _section.Size = _section.SizeChoices[0];

    // The list of the window does it for a moment when its items change.
    _section.Level = null;
    _section.Days = null;
    _section.Size = null;
    await _desk.Changes.LastChange;

    Assert.Equal(
      new() { IsOn = false, Level = LogSeverity.Error, DaysToKeep = 365, FileSizeLimitMegabytes = 1 }, _desk.Saved.Log);
  }

  [Fact]
  [Trait("Requirement", "LOG-4")]
  [Trait("Requirement", "FR-84")]
  public void Refresh_OtherNumbersInTheSettings_AreInTheListsAndTheRestStays()
  {
    var (days, sizes) = (_section.DayChoices, _section.SizeChoices);

    _desk.Changes.Apply(settings => settings with { InterfaceLanguage = InterfaceLanguage.Russian });
    Assert.Same(days, _section.DayChoices);
    Assert.Same(sizes, _section.SizeChoices);
    Assert.Equal("Всё", _section.Level?.Name);

    _desk.Changes.Apply(settings => settings with { Log = new() { DaysToKeep = 21, FileSizeLimitMegabytes = 33 } });
    Assert.Equal((21, 33), (_section.Days?.Value, _section.Size?.Value));
    Assert.Equal([1, 3, 7, 14, 21, 30, 90, 180, 365], _section.DayChoices.Select(choice => choice.Value));
    Assert.Equal([1, 2, 5, 10, 20, 33, 50, 100], _section.SizeChoices.Select(choice => choice.Value));
  }

  [Fact]
  [Trait("Requirement", "LOG-2")]
  public void OpenLogFolder_LogIsOn_OpensAndCreatesTheFolder()
  {
    _section.OpenLogFolder.Execute(null);

    Assert.Equal([_directory.LogFolder + Path.DirectorySeparatorChar], _opened);
    Assert.True(Directory.Exists(_directory.LogFolder));
    Assert.False(_section.HasFolderMessage);
  }

  [Fact]
  [Trait("Requirement", "LOG-3")]
  public void OpenLogFolder_LogIsOff_OpensOnlyAnOldLog()
  {
    _section.IsLogOn = false;
    _section.OpenLogFolder.Execute(null);
    Assert.Equal("There is no log yet, because it is turned off.", _section.FolderMessage);
    Assert.False(Directory.Exists(_directory.LogFolder));
    Assert.Empty(_opened);

    _directory.Create("keyboardswitcher-2026-12-25.log");
    _section.OpenLogFolder.Execute(null);
    Assert.Single(_opened);
    Assert.False(_section.HasFolderMessage);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  [Trait("Requirement", "LOG-2")]
  [Trait("Requirement", "CFG-1")]
  public void OpenLogFolder_NotPossible_TellsIt(bool isReadOnly)
  {
    if (isReadOnly)
    {
      File.WriteAllText(_directory.LogFolder, "A file with this name.");
    }

    _openError = new Win32Exception(5);

    _section.OpenLogFolder.Execute(null);

    Assert.StartsWith("The folder with the log cannot be opened.", _section.FolderMessage, StringComparison.Ordinal);
    Assert.Single(_errors);
    if (isReadOnly)
    {
      File.Delete(_directory.LogFolder);
    }
  }

  [Fact]
  [Trait("Requirement", "TEL-1")]
  [Trait("Requirement", "TEL-4")]
  [Trait("Requirement", "FR-84")]
  public async Task Telemetry_New_IsOffWithoutNamesAndEachChoiceIsSeparate()
  {
    Assert.Equal((false, false, "http://localhost:4317"), (_section.IsTelemetryOn, _section.AreProcessNamesAllowed, _section.Address));

    _section.IsTelemetryOn = true;
    await _desk.Changes.LastChange;
    Assert.Equal(new() { IsOn = true }, _desk.Saved.Telemetry);

    _section.IsTelemetryOn = false;
    _section.AreProcessNamesAllowed = true;
    await _desk.Changes.LastChange;
    Assert.Equal(new() { AreProcessNamesAllowed = true }, _desk.Saved.Telemetry);
  }

  [Fact]
  [Trait("Requirement", "TEL-1")]
  public async Task Address_WhileTyping_IsNotSavedBeforeItIsFinished()
  {
    // Each step is a valid address too.
    foreach (var text in new[] { "http://127.0.0.1", "http://127.0.0.1:5", "http://127.0.0.1:55", " http://127.0.0.1:5555/ " })
    {
      _section.Address = text;

      // A change from elsewhere, for example from the menu.
      _desk.Changes.Apply(settings => settings with { IsAutoCorrectionOn = !settings.IsAutoCorrectionOn });
      Assert.Equal((text, true, ""), (_section.Address, _section.IsAddressChanged, _section.AddressError));
    }

    await _desk.Changes.LastChange;
    Assert.Equal(TelemetryAddress.Default, _desk.Saved.Telemetry.Address);

    _section.FinishAddress();
    await _desk.Changes.LastChange;
    Assert.Equal("http://127.0.0.1:5555", _desk.Saved.Telemetry.Address.ToString());
    Assert.Equal(("http://127.0.0.1:5555", false), (_section.Address, _section.IsAddressChanged));
  }

  [Theory]
  [InlineData("", "must begin with http")]
  [InlineData("localhost:4317", "must begin with http")]
  [InlineData("http://example.com:4317", "only to this computer")]
  [InlineData("http://192.168.1.5:4317", "only to this computer")]
  [InlineData("http://localhost.example.com", "only to this computer")]
  [InlineData("http://localhost@example.com", "only to this computer")]
  [InlineData("http://localhost:70000", "only a port")]
  [InlineData("http://localhost:4317/v1/traces", "only a port")]
  [Trait("Requirement", "SEC-1")]
  [Trait("Requirement", "TEL-1")]
  public async Task FinishAddress_Refused_TellsWhyAndSavesNothing(string text, string expected)
  {
    _section.IsTelemetryOn = true;
    _section.Address = text;
    _section.FinishAddress();
    await _desk.Changes.LastChange;

    Assert.Contains(expected, _section.AddressError, StringComparison.Ordinal);
    Assert.EndsWith("the address is still http://localhost:4317.", _section.AddressError, StringComparison.Ordinal);
    Assert.Equal((text, TelemetryAddress.Default), (_section.Address, _desk.Saved.Telemetry.Address));

    _section.RestoreAddress.Execute(null);
    Assert.Equal(("http://localhost:4317", false), (_section.Address, _section.HasAddressError));
  }
}
