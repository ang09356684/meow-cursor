using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Panel;
using MeowCursor.Core.Text;
using MeowCursor.Panel.Craft;
using MeowCursor.Panel.Pages;

namespace MeowCursor.Panel;

/// <summary>
/// The whole control panel: the cat on knitted cloth on the left, paper with the pages on the right. Port of PanelView.swift.
/// </summary>
internal sealed class PanelView : Grid
{
    /// <summary>The size it opens with. Making the window wider gives all the space to the left side.</summary>
    public static readonly Size Usual = new(1008, 720);

    public const double PageWidth = 568, PageLead = 32, PageInner = PageWidth - PageLead - PageTrail;
    private const double PageTrail = 24;

    private readonly PanelContext context;
    private readonly PanelLeft left;
    private readonly ContentControl page = new() { Focusable = false };
    private readonly Border landing;
    private Ui? ui;
    private object? builtFor;
    private ScrollViewer? scroll;
    private (PanelPage Page, bool IsUsual) shownPage;

    public PanelView(PanelContext context)
    {
        this.context = context;
        left = new PanelLeft(context);
        ColumnDefinitions.Add(new ColumnDefinition());
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(PageWidth) });
        SetColumn(page, 1);
        Children.Add(left);
        Children.Add(page);
        landing = new Border { Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        SetColumnSpan(landing, 2);
        Children.Add(landing);
        AllowDrop = true;
        context.Changed += Update;
        KeyboardNavigation.SetTabNavigation(left, KeyboardNavigationMode.Local);
        Update();
    }

    public StageView Stage => left.Stage;

    public void Detach() => context.Changed -= Update;

    /// <summary>For the whole window: right after a click the focus may be nowhere.</summary>
    public void OnShortcut(KeyEventArgs e)
    {
        if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && context.IsPainting)
        {
            context.UndoPaint();
            e.Handled = true;
            return;
        }
        if (!left.Stage.IsBusy && ZoomButtons.OnShortcut(context.Stage, e.Key, Keyboard.Modifiers))
        {
            left.Stage.Hurry();
            e.Handled = true;
            return;
        }
        if (e.Key != Key.Escape || context.Draft is null) return;
        context.CancelDraft();
        e.Handled = true;
    }

    protected override void OnDragEnter(DragEventArgs e) => OnDragOver(e);

    protected override void OnDragOver(DragEventArgs e)
    {
        var usable = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = usable ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        ShowLanding(usable);
    }

    protected override void OnDragLeave(DragEventArgs e) => ShowLanding(false);

    protected override void OnDrop(DragEventArgs e)
    {
        ShowLanding(false);
        // Only a copy: after a move the other program would delete the file of the user.
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) _ = context.ImportAsync(files);
    }

    private void Update()
    {
        Background = Paint.Brush(context.Theme.Page);
        left.Update();
        // Another page is built; the same page is only brought up to date.
        var key = (context.Page, context.Draft is not null, context.Library.Starter is not null, context.Cat.Id, context.Cat.Name, context.Library.Cats.Count,
            context.Texts.Language, context.Page == PanelPage.Coat ? (context.Swatch, context.Eyes, context.Stage.Brush?.Color, context.Dressed.Wears() == CollarWear.Bell) : default, context.Notice);
        if (!key.Equals(builtFor))
        {
            var samePage = builtFor is not null && scroll is not null && (context.Page, context.Draft is null) == shownPage;
            var offset = samePage ? scroll!.VerticalOffset : 0;
            shownPage = (context.Page, context.Draft is null);
            builtFor = key;
            KeepFocus.Around(page, () =>
            {
                ui = new Ui(context);
                page.Content = BuildPage(ui);
            });
            scroll!.ScrollToVerticalOffset(offset);
        }
        else
        {
            ui!.Update();
        }
        left.Stage.Hurry();
    }

    private void ShowLanding(bool shown)
    {
        if (shown == landing.IsVisible) return;
        landing.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (!shown) return;
        var words = new TextBlock
        {
            Text = context.Texts["import.drop"],
            FontFamily = context.Letters.Hand,
            FontWeight = FontWeights.Bold,
            FontSize = 34,
            Foreground = Paint.Brush(context.Theme.Ink),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var frame = new Drawn((d, size, theme) =>
            d.DrawRoundedRectangle(Paint.Brush(theme.Page, 0.88), Paint.Seam(theme.Ink, 2.5, 9, 7), new Rect(size).Inset(16), 24, 24));
        frame.Update(context.Theme);
        landing.Child = new Grid { Children = { frame, words } };
    }

    // ---- The right side ----

    private UIElement BuildPage(Ui u)
    {
        var content = context.Draft is not null ? NewCat(u) : Pages(u);
        content.Margin = new Thickness(PageLead, 18, PageTrail, 16);
        // Small screens cannot show everything at once.
        var scroller = scroll = SlimScroll.Around(new Grid { Children = { content } }, context.Theme.Ink);
        scroller.SizeChanged += (_, e) => content.MinHeight = Math.Max(0, Math.Min(e.NewSize.Height, Usual.Height + 240) - 34);
        // The thread of the size slider reaches over to the cloth.
        scroller.ClipToBounds = false;
        var paper = new Grid { Children = { scroller } };
        if (context.Notice is { } notice) paper.Children.Add(Notice(u, notice));
        return paper;
    }

    private FrameworkElement Pages(Ui u)
    {
        var tabs = Ui.Row([.. Enum.GetValues<PanelPage>().Select(p => Tab(u, p))]);
        var right = context.Page switch
        {
            PanelPage.Actions => LanguageButton(u),
            PanelPage.Shape => u.Seam(u["shape.reset"], () => context.Change(s => s.Reshape(context.Cat, Core.Settings.PhysiqueLooks.Home(context.Cat))), () => context.Settings.Physiques.ContainsKey(context.Cat.Id)),
            _ => u.Seam(u["coat.reset"], context.ResetCoat, () => context.Settings.CoatEdits.ContainsKey(context.Cat.Id)),
        };
        var name = context.Page.ToString().ToLowerInvariant();
        var hint = u.Add(u.Note(""), t => t.Text = context.IsPainting ? u["paint.hint"] : context.Texts.Format(context.Settings.Paused ? $"hint.{name}.paused" : $"hint.{name}", context.Cat.Name));
        hint.TextWrapping = TextWrapping.Wrap;
        UIElement body = context.Page switch
        {
            PanelPage.Actions => ActionsPage.Build(u),
            PanelPage.Shape => ShapePage.Build(u),
            _ => CoatPage.Build(u),
        };
        return Page(Ui.Ends(tabs, right), hint, body);
    }

    private FrameworkElement NewCat(Ui u)
    {
        var first = context.Library.Starter is not null;
        var import = u.Seam(u["import"], () => CatDialogs.Import(context));
        var second = first ? LanguageButton(u) : u.Seam(u["cancel"], context.CancelDraft);
        second.Margin = new Thickness(8, 0, 0, 0);
        var title = u.Hand(u[first ? "welcome" : "cat.add"], 22);
        title.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        var hint = u.Note(u[first ? "welcome.hint" : "new.hint"]);
        hint.TextWrapping = TextWrapping.Wrap;
        return Page(Ui.Ends(title, Ui.Row(import, second)), hint, NewCatPage.Build(u));
    }

    private static DockPanel Page(FrameworkElement head, FrameworkElement hint, UIElement body)
    {
        head.Height = 46;
        hint.Margin = new Thickness(0, 2, 0, 0);
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(hint, Dock.Top);
        return new DockPanel { Children = { head, hint, body } };
    }

    private UIElement Tab(Ui u, PanelPage page)
    {
        var on = context.Page == page;
        var title = u[$"tab.{page.ToString().ToLowerInvariant()}"];
        var label = u.Hand(title, 22, t => on ? t.Ink : t.Soft);
        var wave = u.Drawn((d, size, theme) =>
        {
            if (on) Yarn.Thread(d, Yarn.Wave(size.Width, size.Height / 2), theme, 3);
        });
        (wave.Height, wave.VerticalAlignment) = (8, VerticalAlignment.Bottom);
        label.VerticalAlignment = VerticalAlignment.Center;
        var button = new StickerButton(new Grid { Height = 44, Children = { label, wave } }, () => context.Open(page)) { Margin = new Thickness(0, 0, 20, 0) };
        return u.Add(button, b =>
        {
            b.Update(context.Theme);
            AutomationProperties.SetName(b, title);
            AutomationProperties.SetItemStatus(b, on ? u["on"] : "");
        });
    }

    /// <summary>With a globe, so it can be found by people who cannot read the current language.</summary>
    private SeamButton LanguageButton(Ui u)
    {
        SeamButton? button = null;
        button = u.Seam(context.Texts.Language.OwnName(), () =>
        {
            var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, FontFamily = context.Letters.Text };
            void Add(string title, Language? language)
            {
                var item = new MenuItem { Header = title, IsChecked = context.Settings.Language == language };
                item.Click += (_, _) => context.Change(s => s with { Language = language });
                menu.Items.Add(item);
            }
            Add(context.Texts.Format("language.system", SystemLanguage.Current.OwnName()), null);
            menu.Items.Add(new Separator());
            foreach (var language in Languages.All) Add(language.OwnName(), language);
            menu.IsOpen = true;
        }, icon: Lettering.Globe);
        AutomationProperties.SetName(button, $"{u["language"]}: {context.Texts.Language.OwnName()}");
        return button;
    }

    private Border Notice(Ui u, string text)
    {
        var words = u.Label(text, t => t.Page);
        words.TextWrapping = TextWrapping.Wrap;
        var close = new StickerButton(Ui.At(u.Label(u["notice.close"], t => t.Page), new Thickness(8, 12, 8, 12)), context.CloseNotice);
        ((TextBlock)close.Content).TextDecorations = TextDecorations.Underline;
        u.Add(close, b =>
        {
            b.Update(context.Theme);
            AutomationProperties.SetName(b, u["notice.close"]);
        });
        var icon = Ui.At(u.Symbol(Lettering.Warning, 16, t => t.Page), new Thickness(0, 0, 12, 0));
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel.SetDock(close, Dock.Right);
        var box = u.Add(new Border(), b => b.Background = Paint.Brush(context.Theme.Ink));
        (box.CornerRadius, box.Padding, box.Margin, box.VerticalAlignment) = (new CornerRadius(14), new Thickness(16, 4, 8, 4), new Thickness(16, 0, 16, 70), VerticalAlignment.Bottom);
        box.Child = new DockPanel { Children = { icon, close, Ui.At(words, new Thickness()) } };
        AutomationProperties.SetLiveSetting(words, AutomationLiveSetting.Assertive);
        // Without this event screen readers would say nothing.
        words.Loaded += (_, _) => UIElementAutomationPeer.CreatePeerForElement(words)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        return box;
    }
}
