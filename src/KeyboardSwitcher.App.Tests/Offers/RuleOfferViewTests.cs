using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using KeyboardSwitcher.App.Offers;
using KeyboardSwitcher.App.Settings;
using KeyboardSwitcher.App.Tests.SettingsPages;
using KeyboardSwitcher.App.Tests.Tray;
using KeyboardSwitcher.App.Tests.Views;
using KeyboardSwitcher.App.Tray;
using KeyboardSwitcher.Core.Rules;
using KeyboardSwitcher.Core.Settings;

namespace KeyboardSwitcher.App.Tests.Offers;

/// <summary>The offer is only drawn into a picture. The real window is a part of the input tests.</summary>
public sealed class RuleOfferViewTests
{
  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "FR-81")]
  [Trait("Requirement", "FR-82")]
  public void Draw_StatesOfTheOffer_AreReadableAndComplete() => InterfaceThread.Run(() =>
  {
    var (english, russian) = (InterfaceLanguage.English, InterfaceLanguage.Russian);
    var pictures = new List<ViewPicture>();

    Add(english, "Light", "Git");
    Add(russian, "Dark", "МЫ");
    Add(russian, "Light", new('ж', WordRule.MaxTextLength));
    Add(russian, "Light", "Git", isSaved: false);
    Add(english, "HC", "МЫ");
    Add(russian, "Dark", "Git", scale: 2);
    Add(english, "Light", "МЫ", textScale: 2.25);
    AddMenu(russian, "Light", new('ж', WordRule.MaxTextLength));

    ViewPicture.Save("rule-offer", pictures, columns: 3);

    void Add(
      InterfaceLanguage language, string theme, string word, bool isSaved = true, double scale = 1, double textScale = 1)
    {
      var (model, desk) = Create(language);
      model.Offer(word);
      if (!isSaved)
      {
        desk.Error = SettingsSaveError.NoWriteAccess;
        model.Accept.Execute(null);
        ViewPicture.WaitFor(model.LastAccept);
      }

      var view = new RuleOfferView(model);
      view.SetTextScale(textScale);
      ViewPicture.Arrange(view, theme);
      Check(view, theme, scale);
    }

    void AddMenu(InterfaceLanguage language, string theme, string word)
    {
      var (model, desk) = Create(language);
      model.Offer(word);
      var menu = new TrayMenu(new(desk.Changes, () => { }, () => { }, model));
      ViewPicture.Arrange(menu, theme);

      // A real menu follows the size of its bound texts, but a drawn one has to be told.
      menu.Measure(new(1000, 1000));
      menu.Arrange(new(menu.DesiredSize));
      ViewPicture.Update(menu);
      Check(menu, theme, 1);
    }

    void Check(FrameworkElement view, string theme, double scale)
    {
      var picture = ViewPicture.Draw(view, scale);
      picture.AssertNoCutTexts();
      if (theme != "HC")
      {
        picture.AssertColors(isLight: theme == "Light");
      }

      pictures.Add(picture);
    }
  });

  /// <summary>A control with the focus would take the keys from the text of the user.</summary>
  [Fact]
  [Trait("Requirement", "FR-54")]
  public void Buttons_Offer_AreNamedAndTakeNoFocus() => InterfaceThread.Run(() =>
  {
    var (model, _) = Create(InterfaceLanguage.English);
    model.Offer("Git");
    var view = new RuleOfferView(model);
    ViewPicture.Arrange(view, "Light");

    var buttons = ViewPicture.FindVisible<Button>(view).ToArray();

    Assert.Equal(
      ["Add the rule", "No"],
      buttons.Select(button => UIElementAutomationPeer.CreatePeerForElement(button).GetName()));
    Assert.All(ViewPicture.FindVisible<Control>(view), control => Assert.False(control.Focusable));
  });

  /// <summary>The way for the keyboard and for a screen reader, which cannot reach the window.</summary>
  [Fact]
  [Trait("Requirement", "FR-54")]
  [Trait("Requirement", "FR-75")]
  public void Menu_OpenOffer_HasAnItemThatAcceptsIt() => InterfaceThread.Run(() =>
  {
    var (model, desk) = Create(InterfaceLanguage.English);
    var menu = new TrayMenu(new(desk.Changes, () => { }, () => { }, model));
    ViewPicture.Arrange(menu, "Light");
    Assert.Equal(4, GetItems().Length);

    model.Offer("Git");
    ViewPicture.Update(menu);
    var items = GetItems();
    Assert.Equal(5, items.Length);
    Assert.Equal("Do not correct “Git” any more", UIElementAutomationPeer.CreatePeerForElement(items[0]).GetName());

    items[0].RaiseEvent(new(MenuItem.ClickEvent));
    ViewPicture.WaitFor(model.LastAccept);
    ViewPicture.Update(menu);
    Assert.Equal("Git", desk.Saved.WordRules[^1].Text);
    Assert.Equal(4, GetItems().Length);

    MenuItem[] GetItems() => [.. menu.Items.OfType<MenuItem>().Where(item => item.Visibility == Visibility.Visible)];
  });

  private static (RuleOfferModel Model, SettingsDesk Desk) Create(InterfaceLanguage language)
  {
    var desk = new SettingsDesk(language: language);
    return (new(desk.Changes, _ => { }, () => true, action => action(), new TimerClock()), desk);
  }
}
