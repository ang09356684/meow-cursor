using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Core.Settings;
using MeowCursor.Core.Text;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel;

internal enum PanelPage { Actions, Shape, Coat }

/// <summary>A cat that is being made and not added yet.</summary>
internal sealed record CatDraft(string Template, string Name = "")
{
    public Coat Coat => CoatTemplates.All.First(c => c.Id == Template);

    public string Title(Texts texts) => CatNames.Clean(Name, texts.Kind(Coat));
}

/// <summary>
/// What the control panel shows at this moment. The pages read from here and call the functions here; everything they change
/// ends in <see cref="Changed"/>. It never touches the desktop: settings go through the store, like on the Mac.
/// </summary>
internal sealed class PanelContext
{
    private readonly SettingsStore store;
    private readonly Action<Mode> playOnDesktop;
    private readonly Action<bool> stepAside;
    private readonly IStartupEntry startup;
    private bool dark, dragging;
    private Coat? held;

    /// <param name="library">All cats.</param>
    /// <param name="store">The settings.</param>
    /// <param name="dark">Dark colours.</param>
    /// <param name="playOnDesktop">Lets the cat on the desktop show a motion.</param>
    /// <param name="stepAside">Hides the cat on the desktop, or it would cover the place that is painted.</param>
    /// <param name="startup">Opens the cat when the user signs in.</param>
    public PanelContext(CatLibrary library, SettingsStore store, bool dark, Action<Mode> playOnDesktop, Action<bool> stepAside, IStartupEntry startup)
    {
        this.store = store;
        this.dark = dark;
        this.playOnDesktop = playOnDesktop;
        this.stepAside = stepAside;
        this.startup = startup;
        Library = library;
        Texts = new Texts(SystemLanguage.Resolve(store.Current.Language));
        // The very first time the page for a new cat is open already, with one coat picked.
        if (library.Starter is not null) Draft = new CatDraft(CoatTemplates.FirstPick.Id);
        Stage = new PanelStage(Shown) { Asleep = Settings.Paused };
        Stage.Changed += Notify;
        Theme = new PanelTheme(Shown, dark);
    }

    /// <summary>Something that can be seen is different.</summary>
    public event Action? Changed;

    public CatLibrary Library { get; }
    public UserSettings Settings => store.Current;
    public PanelArt Art { get; } = new();
    public PanelStage Stage { get; }
    public Texts Texts { get; private set; }
    public PanelTheme Theme { get; private set; }
    public PanelPage Page { get; private set; } = PanelPage.Actions;
    public CatDraft? Draft { get; private set; }

    /// <summary>A message about something that did not work.</summary>
    public string? Notice { get; private set; }

    /// <summary>The colour that is being changed on the coat page.</summary>
    public string Swatch { get; private set; } = "main";

    /// <summary>The eye that is being changed.</summary>
    public EyeSide Eyes { get; private set; }

    public bool IsPainting => Stage.Brush is not null;

    /// <summary>The current cat as it is in the library, without the user's changes.</summary>
    public Coat Cat => Library.Find(Settings.CatId) ?? Library.Cats[0];

    /// <summary>The current cat as it is drawn.</summary>
    public Coat Dressed => Settings.Dressed(Cat);

    /// <summary>The large cat: while a new one is made, that one.</summary>
    public Coat Shown => Draft is { } draft ? draft.Coat with { Id = "draft" } : Dressed;

    /// <summary>A slider is being dragged. Only the large cat and the one on the desktop follow; the rest waits until the end.</summary>
    public bool Dragging
    {
        get => dragging;
        set
        {
            if (value == dragging) return;
            dragging = value;
            held = value ? Shown : null;
            Notify();
        }
    }

    public Lettering Letters => letters ??= new Lettering(Texts.Language);
    private Lettering? letters;

    public void SetDark(bool wanted)
    {
        dark = wanted;
        Notify();
    }

    /// <summary>Settings or cats changed, here or from the notification area.</summary>
    public void Refresh()
    {
        var language = SystemLanguage.Resolve(Settings.Language);
        if (language != Texts.Language) (Texts, letters) = (new Texts(language), null);
        Stage.Asleep = Settings.Paused;
        Stage.Coat = Shown;
        Notify();
    }

    public void Change(Func<UserSettings, UserSettings> change) => store.Update(change);

    /// <summary>What will really happen, also when it was switched off in the task manager.</summary>
    public bool StartsWithWindows
    {
        get => startup.IsOn;
        set
        {
            if (startup.TrySet(value))
            {
                Change(s => s with { StartsWithWindows = value });
                return;
            }
            Notice = Texts["startup.failed"];
            Notify();
        }
    }

    // ---- What the user does ----

    public void Open(PanelPage page)
    {
        Stage.Brush = null;
        Page = page;
        Notify();
    }

    public void PickSwatch(string id)
    {
        if (Stage.Brush is { } brush)
        {
            Stage.Brush = brush with { Color = id };
            return;
        }
        if (id == "eye" && Swatch != "eye") Eyes = EyeSides.StartFor(Dressed);
        Swatch = id;
        if (id is "eye" or "nose" or "earInner" or "smudge") Stage.TurnTo(PanelFacing.Front);
        Notify();
    }

    public void PickEyes(EyeSide side)
    {
        Eyes = side;
        Notify();
    }

    public void PickCat(string id)
    {
        Stage.Brush = null;
        (Draft, Notice) = (null, null);
        Library.EndWelcome();
        var other = id != Settings.CatId;
        Change(s => s with { CatId = id });
        if (other) Eyes = EyeSides.StartFor(Dressed);
        Refresh();
        if (other) Stage.Play(Mode.Meow);
    }

    public void Play(Mode mode)
    {
        Stage.Play(mode);
        if (!Settings.Paused) playOnDesktop(mode);
    }

    public void StartDraft()
    {
        if (Draft is not null) return;
        Stage.Brush = null;
        (Draft, Notice) = (new CatDraft(CoatTemplates.All[0].Id), null);
        Refresh();
    }

    public void EditDraft(Func<CatDraft, CatDraft> change)
    {
        if (Draft is null) return;
        Draft = change(Draft);
        Refresh();
    }

    public void CancelDraft()
    {
        if (Draft is null) return;
        (Draft, Notice) = (null, null);
        Library.EndWelcome();
        Refresh();
    }

    public void AddDraft()
    {
        if (Draft is not { } draft) return;
        Attempt(Texts.Format("notice.add", draft.Title(Texts)), () =>
        {
            var name = draft.Title(Texts);
            // After the first cat people want to play; after another one they usually change its colours.
            var first = Library.Starter is not null;
            var cat = first ? Library.Adopt(draft.Coat, name) : Library.Add(draft.Coat, name);
            Page = first ? PanelPage.Actions : PanelPage.Coat;
            PickCat(cat.Id);
        });
    }

    public void Rename(string name) => Attempt(Texts["notice.rename"], () => Library.Rename(Cat.Id, name));

    public void Remove()
    {
        var gone = Cat;
        Attempt(Texts.Format("notice.remove", gone.Name), () =>
        {
            Library.Remove(gone.Id);
            Change(s => s.Forget(gone.Id));
            Page = PanelPage.Actions;
            PickCat(Library.Cats[0].Id);
        });
    }

    /// <summary>Writes the cat as it looks now, with all changes.</summary>
    public void Export(string path)
    {
        var cat = Dressed;
        Attempt(Texts.Format("notice.export", cat.Name), () => Core.SafeFile.Write(path, CatFile.Write(cat)));
    }

    /// <summary>Adds cats from files. The files may be on a slow network, so they are read on another thread.</summary>
    public async Task ImportAsync(IReadOnlyList<string> paths)
    {
        const int most = 50, nameLength = 40;
        var read = await Task.Run(() => paths.Take(most).Select(path =>
        {
            try
            {
                return (Path: path, Cat: CatFile.Load(path), Error: null);
            }
            catch (CatFileException e)
            {
                return (Path: path, Cat: (Coat?)null, Error: (Exception?)e);
            }
        }).ToList());

        Coat? came = null;
        string? trouble = null;
        foreach (var (path, cat, error) in read)
        {
            var name = Path.GetFileName(path);
            try
            {
                if (cat is null) throw error!;
                var added = Library.Bring(cat);
                came ??= added;
            }
            catch (Exception e) when (PanelNotice.CanExplain(e))
            {
                trouble ??= PanelNotice.Explain(Texts, Texts.Format("notice.add", name.Length > nameLength ? name[..nameLength] : name), e);
            }
        }
        if (came is not null)
        {
            Page = PanelPage.Actions;
            PickCat(came.Id);
        }
        Notice = trouble;
        Notify();
    }

    // ---- Painting ----

    /// <summary>Hides the cat on the desktop while the pointer is on the canvas.</summary>
    public void StepAside(bool wanted) => stepAside(wanted);

    public void StartPainting()
    {
        Notice = null;
        // The base colour could not be seen on most cats.
        Stage.Brush = new PaintBrush(Cat.Inks().FirstOrDefault(c => c != "base") ?? "base");
    }

    public void StopPainting() => Stage.Brush = null;

    public void EditBrush(Func<PaintBrush, PaintBrush> change)
    {
        if (Stage.Brush is { } brush) Stage.Brush = change(brush);
    }

    /// <summary>The mouse button is up: the cat on the desktop gets the stroke too.</summary>
    public void Keep(CoatStroke stroke)
    {
        var before = Settings.PaintedOn(Cat);
        var after = CoatBrush.Add(stroke, before);
        if (CoatBrush.Fits(Settings.Draw(Cat, after).Dressed(Cat)))
        {
            if (stroke.IsEmpty) Stage.Wet = [];
            else Repaint(before, after);
            return;
        }
        Stage.Wet = [];
        SayFull();
    }

    public void UndoPaint()
    {
        if (Stage.TakeBack() is { } before) Change(s => s.Draw(Cat, before));
    }

    public void ClearPaint()
    {
        if (Settings.PaintedOn(Cat) is { Count: > 0 } before) Repaint(before, []);
    }

    public void ResetCoat()
    {
        if (IsPainting) ClearPaint();
        Change(s => s.ResetCoat(Cat));
    }

    /// <summary>More would not fit into a file.</summary>
    public void SayFull()
    {
        Notice = Texts["paint.full"];
        Notify();
    }

    private void Repaint(IReadOnlyList<CoatShape> before, IReadOnlyList<CoatShape> after)
    {
        Stage.Remember(before);
        Change(s => s.Draw(Cat, after));
    }

    public void CloseNotice()
    {
        Notice = null;
        Notify();
    }

    private void Attempt(string whatFailed, Action action)
    {
        try
        {
            action();
            Notice = null;
        }
        catch (Exception e) when (PanelNotice.CanExplain(e))
        {
            Notice = PanelNotice.Explain(Texts, whatFailed, e);
        }
        Notify();
    }

    private void Notify()
    {
        Theme = new PanelTheme(held ?? Shown, dark) is var theme && theme == Theme ? Theme : theme;
        Changed?.Invoke();
    }
}
