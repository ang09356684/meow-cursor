using System.Numerics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Panel;
using Vector = System.Windows.Vector;

namespace MeowCursor.Tests;

/// <summary>Going closer to the large cat: the wheel, the buttons, moving, turning, and painting in a close look. Port of testZoom.swift.</summary>
public sealed class PanelZoomTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "MeowCursor.Tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    private static readonly Coat White = CoatTemplates.All.First(c => c.Id == "white");

    private static PanelStage Stage(Coat? coat = null)
    {
        var stage = new PanelStage(coat ?? CoatTemplates.FirstPick);
        Settle(stage);
        return stage;
    }

    private static void Settle(PanelStage stage, int frames = 90)
    {
        for (var i = 0; i < frames; i++) stage.Step(1 / 60f);
    }

    /// <summary>What of the world is at a place on the canvas.</summary>
    private static Vector2 Under(PanelStage stage, Vector2 spot) => stage.Centre + spot * stage.Span;

    /// <summary>How far the head is from the middle of the picture. 0.5 is the edge.</summary>
    private static float HeadOff(PanelStage stage)
    {
        var d = (Rig.Build(stage.Pose, stage.Yaw, stage.Shown, new RigView(Vector2.One, 1, 0, 0, 0)).HeadScreen - stage.Centre) / stage.Span;
        return Math.Max(Math.Abs(d.X), Math.Abs(d.Y));
    }

    private static void Near(Vector2 wanted, Vector2 got, float within = 0.002f) => Assert.True(Vector2.Distance(wanted, got) < within, $"{got} instead of {wanted}");

    [Fact]
    public void The_whole_cat_is_the_smallest_and_looks_like_before()
    {
        var stage = Stage();
        Assert.Equal((PanelLook.Whole, false), (stage.Look, stage.IsCloseUp));
        Assert.Equal((stage.Frame.Span, stage.Frame.Centre), (stage.Span, stage.Centre));
        var whole = (stage.Span, stage.Centre);
        stage.Zoom(0.6f, new Vector2(0.2f, 0.1f));
        Settle(stage);
        Assert.Equal((whole, PanelLook.Whole), ((stage.Span, stage.Centre), stage.Look));
        stage.Pan(new Vector2(0.3f, 0));
        Settle(stage);
        Assert.Equal(whole, (stage.Span, stage.Centre));

        // There and back again.
        stage.Zoom(5, new Vector2(-0.2f, 0.3f));
        Settle(stage);
        stage.Pan(new Vector2(0.2f, -0.1f));
        stage.See(PanelLook.Whole);
        Settle(stage);
        Assert.Equal((whole, false), ((stage.Span, stage.Centre), stage.IsLively));
    }

    [Fact]
    public void What_the_pointer_is_on_stays_there()
    {
        var stage = Stage();
        var whole = stage.Span;
        var spot = new Vector2(0.06f, 0.10f);
        var at = Under(stage, spot);
        stage.Zoom(2.4f, spot);
        Assert.Equal(whole, stage.Span);       // it goes there slowly
        Assert.True(stage.IsLively);
        for (var i = 0; i < 90; i++)
        {
            stage.Step(1 / 60f);
            Near(at, Under(stage, spot), 0.02f);   // the cat breathes a little
        }
        Assert.Equal(whole / 2.4f, stage.Span, 0.001f);
        Assert.Null(stage.Look);

        for (var i = 0; i < 12; i++) stage.Zoom(1.6f, spot);
        Settle(stage);
        Assert.Equal((whole / 8, true), (stage.Span, stage.IsClosest));
        Near(at, Under(stage, spot), 0.02f);
        for (var i = 0; i < 4; i++) stage.Zoom(0.5f, spot);
        Settle(stage);
        Assert.Equal((whole, PanelLook.Whole, false), (stage.Span, stage.Look, stage.IsClosest));

        // Almost the whole cat is meant to be the whole cat.
        stage.Zoom(1.3f);
        stage.Zoom(1 / 1.25f);
        Settle(stage);
        Assert.Equal((whole, PanelLook.Whole), (stage.Span, stage.Look));
    }

    [Fact]
    public void Nobody_gets_lost_beside_the_cat()
    {
        var stage = Stage();
        var (span, centre) = (stage.Span, stage.Centre);
        stage.Zoom(4);
        Settle(stage);
        var before = stage.Centre;
        stage.Pan(new Vector2(0.05f, 0.04f));
        Near(before + new Vector2(0.05f, 0.04f), stage.Centre);
        foreach (var way in (Vector2[])[new(99, 0), new(-99, 0), new(0, 99), new(0, -99)])
        {
            stage.Pan(way);
            var d = Vector2.Abs(stage.Centre - centre) + new Vector2(stage.Span / 2);
            Assert.True(Math.Max(d.X, d.Y - PanelLens.Trim * stage.Span / Framing.Side) <= span / 2 + 0.001f, $"{way}: {d}");
        }
    }

    [Fact]
    public void The_head_stays_in_view_whatever_the_cat_does()
    {
        var stage = Stage();
        stage.See(PanelLook.Head);
        Settle(stage);
        Assert.True(stage.Span < 1 && HeadOff(stage) < 0.1f, $"{stage.Span}, {HeadOff(stage)}");
        var near = stage.Span;
        foreach (var facing in Enum.GetValues<PanelFacing>())
        {
            stage.TurnTo(facing);
            Settle(stage);
            Assert.True(HeadOff(stage) < 0.12f && Math.Abs(stage.Span - near) < 0.001f, $"{facing}: {HeadOff(stage)}");
        }
        stage.Grab();
        stage.Drag(1.3f, 0.05f);
        stage.Release(stopped: false);
        Settle(stage);
        Assert.True(HeadOff(stage) < 0.12f);

        foreach (var action in PanelMotion.Rows.SelectMany(r => r.Actions))
        {
            stage.Play(action.Mode);
            for (var i = 0; i < action.Length * 60; i++)
            {
                stage.Step(1 / 60f);
                Assert.True(HeadOff(stage) < 0.5f, $"{action.Mode} after {i / 60f:0.0} s: {HeadOff(stage):0.00}");
            }
        }
    }

    [Fact]
    public void Another_cat_and_the_end_of_painting_show_the_whole_cat()
    {
        var stage = Stage();
        stage.See(PanelLook.Head);
        stage.Coat = stage.Coat with { Eye = "#112233" };
        Assert.Equal(PanelLook.Head, stage.Look);       // the same cat in another colour
        stage.Coat = White;
        Assert.Equal(PanelLook.Whole, stage.Look);

        stage.See(PanelLook.Body);
        stage.Brush = new PaintBrush("main");
        Assert.Equal(PanelLook.Body, stage.Look);
        stage.Zoom(1.2f);
        Assert.Null(stage.Look);
        stage.Brush = null;
        Assert.Equal(PanelLook.Whole, stage.Look);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_body_can_be_seen_whole_and_close(bool largest)
    {
        var stage = Stage(CoatTemplates.FirstPick with { Physique = Physique.Fields.Aggregate(new Physique(), (b, f) => f.With(b, largest ? f.Max : f.Min)) });
        var whole = (stage.Span, stage.Centre);
        stage.See(PanelLook.Head);
        Settle(stage);
        Assert.True(HeadOff(stage) < 0.12f && stage.Span < whole.Span * 0.75f, $"{HeadOff(stage)}, {stage.Span} of {whole.Span}");
        stage.See(PanelLook.Whole);
        Settle(stage);
        Assert.Equal(whole, (stage.Span, stage.Centre));
    }

    [Fact]
    public void Says_so_only_when_something_changed()
    {
        var stage = Stage();
        var told = 0;
        stage.Changed += () => told++;
        stage.Zoom(1.5f);
        stage.Zoom(1.1f);
        stage.Pan(new Vector2(0.1f, 0));
        Assert.Equal(1, told);
        stage.See(PanelLook.Whole);
        Assert.Equal(2, told);
    }

    /// <summary>On the way back the cat is still larger than the canvas, so the hoop stays until it fits.</summary>
    [Fact]
    public void The_hoop_stays_until_the_whole_cat_is_there()
    {
        var stage = Stage();
        stage.Zoom(8);
        Settle(stage);
        stage.See(PanelLook.Whole);
        var told = 0;
        stage.Changed += () => told++;
        stage.Step(1 / 60f);
        Assert.Equal((PanelLook.Whole, true, 0), (stage.Look, stage.IsCloseUp, told));
        Settle(stage);
        Assert.Equal((false, 1), (stage.IsCloseUp, told));
    }

    [Fact]
    public void Turning_on_the_way_to_the_head_still_ends_there()
    {
        var stage = Stage();
        stage.See(PanelLook.Head);
        Settle(stage, 6);
        stage.TurnTo(PanelFacing.Back);
        Settle(stage);
        Assert.Equal(PanelLook.Head, stage.Look);
        Assert.True(HeadOff(stage) < 0.12f, $"{HeadOff(stage)}");
    }

    [Fact]
    public void Slow_pictures_leave_time_for_the_mouse()
    {
        Assert.Equal(1 / 75.0, StageView.ShortestWait(0.002, 0.002));
        Assert.Equal(1 / 75.0, StageView.ShortestWait(0.150, 0.002));   // only one was slow
        Assert.Equal(0.044, StageView.ShortestWait(0.022, 0.025), 6);
    }

    [Fact]
    public void The_first_points_decide_between_turning_and_moving()
    {
        var (drag, turn, move) = StageDrag.Start(isCloseUp: true).Add(new Vector2(1, 2));
        Assert.Equal((DragWay.Open, 0f, 0f), (drag.Way, turn, move));
        (drag, turn, move) = drag.Add(new Vector2(0, 3));
        Assert.Equal((DragWay.Move, 0f, 5f), (drag.Way, turn, move));     // nothing of the way is lost
        (drag, turn, move) = drag.Add(new Vector2(30, 1));
        Assert.Equal((DragWay.Move, 0f, 1f), (drag.Way, turn, move));     // and it stays like that

        (drag, turn, move) = StageDrag.Start(isCloseUp: true).Add(new Vector2(-6, 3));
        Assert.Equal((DragWay.Turn, -6f, 0f), (drag.Way, turn, move));
        (_, turn, move) = drag.Add(new Vector2(0, 40));
        Assert.Equal((0f, 0f), (turn, move));

        // The whole cat turns at once, as before.
        (drag, turn, move) = StageDrag.Start(isCloseUp: false).Add(new Vector2(1, 50));
        Assert.Equal((DragWay.Turn, 1f, 0f), (drag.Way, turn, move));
    }

    // ---- The panel ----

    [Fact]
    public void Wheel_buttons_and_keys() => PanelPageTests.OnUiThread(() =>
    {
        var library = new CatLibrary(folder: null, "三花貓", _ => { });
        var context = new PanelContext(library, new SettingsStore(Path.Combine(folder, "settings.json")), dark: false, _ => { }, _ => { }, new PretendStartupEntry());
        context.CancelDraft();
        var view = PanelPageTests.Lay(context);
        var stage = context.Stage;
        Settle(stage);
        var (span, side) = (stage.Span, view.Stage.ActualWidth);
        Button? Find(string key) => PanelPageTests.All(view).OfType<Button>().SingleOrDefault(b => b.Visibility == Visibility.Visible && AutomationProperties.GetName(b) == context.Texts[key]);
        void Press(string key)
        {
            Find(key)!.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Settle(stage);
        }

        // The wheel: forward is closer.
        var at = new Point(side * 0.56, side * 0.4);
        var spot = new Vector2(0.06f, 0.1f);
        var there = Under(stage, spot);
        Assert.Null(Find("paint.view.whole"));
        view.Stage.Wheel(at, 120 * 3);
        Settle(stage);
        Assert.Equal(span / MathF.Pow(1.18f, 3), stage.Span, 0.001f);
        Near(there, Under(stage, spot), 0.02f);
        Assert.NotNull(Find("paint.view.whole"));

        // The right button moves the picture along with the mouse.
        var before = Under(stage, Vector2.Zero);
        view.Stage.Slide(new Vector(-20, 10));
        Near(before + new Vector2(20, 10) * (float)(stage.Span / side), Under(stage, Vector2.Zero));
        view.Stage.Wheel(at, -120 * 4);
        Settle(stage);
        Assert.Equal((PanelLook.Whole, span), (stage.Look, stage.Span));
        Assert.Null(Find("paint.view.whole"));

        Press("zoom.in");
        Press("zoom.in");
        Assert.Equal(span / 2.25f, stage.Span, 0.001f);
        Press("zoom.out");
        Assert.Equal(span / 1.5f, stage.Span, 0.001f);
        Press("paint.view.whole");
        Assert.Equal(span, stage.Span);
        Press("zoom.out");                                     // nothing happens, but it can still be reached with the keyboard
        Assert.True(Find("zoom.out")!.IsEnabled);
        Assert.Equal(span, stage.Span);

        foreach (var (key, keys, isClose) in ((Key, ModifierKeys, bool)[])
            [(Key.OemPlus, ModifierKeys.Control, true), (Key.OemMinus, ModifierKeys.Control, false), (Key.Add, ModifierKeys.Control, true), (Key.D0, ModifierKeys.Control, false),
             (Key.OemPlus, ModifierKeys.Control | ModifierKeys.Shift, true), (Key.NumPad0, ModifierKeys.Control, false)])
        {
            Assert.True(ZoomButtons.OnShortcut(stage, key, keys));
            Settle(stage);
            Assert.Equal(isClose, stage.IsCloseUp);
        }
        Assert.False(ZoomButtons.OnShortcut(stage, Key.OemPlus, ModifierKeys.None));
        Assert.False(ZoomButtons.OnShortcut(stage, Key.OemPlus, ModifierKeys.Control | ModifierKeys.Alt));   // AltGr, for letters
        Assert.False(ZoomButtons.OnShortcut(stage, Key.Z, ModifierKeys.Control));

        // Another page keeps the close look; switching a patch does not, because it may be somewhere else.
        stage.See(PanelLook.Head);
        context.Open(PanelPage.Coat);
        Assert.Equal(PanelLook.Head, stage.Look);
        Press2(context.Texts.Marking(context.Cat.Groups()[0]));
        Assert.Equal(PanelLook.Whole, stage.Look);
        context.Art.Dispose();

        void Press2(string name)
        {
            view.UpdateLayout();
            PanelPageTests.All(view).OfType<Button>().Single(b => AutomationProperties.GetName(b) == name).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dragging_turns_or_moves_also_while_painting(bool isPainting) => PanelPageTests.OnUiThread(() =>
    {
        var library = new CatLibrary(folder: null, "三花貓", _ => { });
        var context = new PanelContext(library, new SettingsStore(Path.Combine(folder, "settings.json")), dark: false, _ => { }, _ => { }, new PretendStartupEntry());
        context.CancelDraft();
        context.Open(PanelPage.Coat);
        if (isPainting) context.StartPainting();
        var view = PanelPageTests.Lay(context).Stage;
        var stage = context.Stage;
        Settle(stage);
        var side = view.ActualWidth;

        // Presses, moves in small steps like a mouse, and lets go. Returns how far the cat turned and the picture moved.
        (float Turned, Vector2 Moved) Drag(MouseButton button, double x, double y, double fromX = 0.5, double fromY = 0.5)
        {
            var (yaw, centre) = (stage.Yaw, stage.Centre);
            var at = new Point(side * fromX, side * fromY);
            view.Press(at, button);
            for (var i = 1; i <= 20; i++) view.MoveTo(at + new Vector(x, y) * (i / 20.0));
            var result = (stage.Yaw - yaw, stage.Centre - centre);
            view.LetGo();
            return result;
        }

        // The whole cat: only sideways, and the right button does nothing.
        var whole = Drag(MouseButton.Left, 40, 60);
        Assert.Equal(40 * 0.012f, whole.Turned, 0.001f);
        Assert.Equal(Vector2.Zero, whole.Moved);
        Assert.Equal((0f, Vector2.Zero), Drag(MouseButton.Right, 40, 60));

        stage.See(PanelLook.Head);
        stage.Zoom(3);
        Settle(stage);
        var points = stage.Span / side;
        var up = Drag(MouseButton.Left, 6, -40);
        Assert.Equal(0, up.Turned);                            // it does not even turn a little
        Near(new Vector2(0, (float)(-40 * points)), up.Moved);
        var across = Drag(MouseButton.Left, 40, 6);
        Assert.Equal(40 * 0.012f, across.Turned, 0.001f);
        var any = Drag(MouseButton.Right, -20, 15);
        Assert.Equal(0, any.Turned);
        Near(new Vector2(20, 15) * (float)points, any.Moved);
        Settle(stage);

        // A second button changes nothing until the first one is up.
        view.Press(new Point(side / 2, side / 2), MouseButton.Right);
        view.Press(new Point(side / 2, side / 2), MouseButton.Left);
        var (yaw, centre) = (stage.Yaw, stage.Centre);
        view.MoveTo(new Point(side / 2 + 12, side / 2));
        Assert.Equal(yaw, stage.Yaw);
        Near(centre + new Vector2((float)(-12 * points), 0), stage.Centre);
        view.LetGo();
        centre = stage.Centre;
        view.MoveTo(new Point(side / 2 + 40, side / 2 + 40));   // no button any more
        Assert.Equal((yaw, centre), (stage.Yaw, stage.Centre));

        if (!isPainting)
        {
            context.Art.Dispose();
            return;
        }
        // On the cat the left button paints, and only there.
        view.Canvas.Drawn = Rig.Build(stage.Pose, stage.Yaw, stage.Shown, new RigView(new Vector2((float)side), stage.Span / (float)side, 0.011f, 0.026f, 0) { Centre = stage.Centre });
        var painted = Drag(MouseButton.Left, 10, 30);
        Assert.Equal((0f, Vector2.Zero), painted);
        Assert.NotEmpty(context.Settings.PaintedOn(context.Cat));
        var count = context.Settings.PaintedOn(context.Cat).Count;
        Assert.NotEqual(Vector2.Zero, Drag(MouseButton.Right, 10, 20).Moved);
        Assert.NotEqual(Vector2.Zero, Drag(MouseButton.Left, 0, -20, fromY: 0.98).Moved);   // outside of the hoop
        Assert.Equal(count, context.Settings.PaintedOn(context.Cat).Count);
        context.Art.Dispose();
    });

    [Fact]
    public void In_a_close_look_the_finest_brush_paints_where_the_mouse_is() => PanelPageTests.OnUiThread(() =>
    {
        var library = new CatLibrary(folder: null, "小白", _ => { });
        var context = new PanelContext(library, new SettingsStore(Path.Combine(folder, "settings.json")), dark: false, _ => { }, _ => { }, new PretendStartupEntry());
        context.EditDraft(d => d with { Template = "white" });
        context.AddDraft();
        context.Open(PanelPage.Coat);
        var stage = context.Stage;
        stage.TurnTo(PanelFacing.Left);
        context.StartPainting();
        stage.See(PanelLook.Body);
        Settle(stage);
        var spot = new Vector2(0, 0.05f);
        for (var i = 0; i < 8; i++) stage.Zoom(1.5f, spot);
        context.EditBrush(b => b.WithKnob(0));
        Settle(stage);
        Assert.True(stage.IsClosest);

        const int side = 400;
        var size = new Size(side, side);
        var canvas = new PaintCanvas(context) { Drawn = RigNow() };
        Point On(float x, float y) => new((0.5 + x) * side, (0.5 - y) * side);
        Assert.True(canvas.Press(On(-0.1f, 0.05f), size));
        canvas.Paint(On(0, 0.05f), size);
        canvas.Paint(On(0.1f, 0.05f), size);
        canvas.Lift();
        var painted = context.Settings.PaintedOn(context.Cat);
        Assert.Single(painted);

        // The line is where the mouse went, and no wider than the brush.
        using var graphics = Drawing.GraphicsDevice.Create(software: true);
        using var renderer = new Drawing.CatRenderer(graphics);
        using var picture = new Drawing.Picture(graphics, side, side);
        var pixels = Array.Empty<byte>();
        void Look()
        {
            renderer.Draw(picture.Target, side, side, RigNow(), stage.Shown);
            pixels = picture.Read();
        }
        Look();
        bool IsOrange(float x, float y) => On(x, y) is var p && ((int)p.Y * side + (int)p.X) * 4 is var i && pixels[i + 2] - pixels[i] > 60;
        Assert.All((float[])[-0.1f, 0, 0.1f], x => Assert.True(IsOrange(x, 0.05f)));
        Assert.False(IsOrange(0, 0.12f) || IsOrange(0, -0.02f));

        // Outside of the hoop nobody can see the cat: that turns it and never paints.
        Assert.False(canvas.Press(On(0, -0.46f), size));
        Assert.False(canvas.Press(On(0, 0.48f), size));
        // A stroke that leaves the hoop and comes back somewhere else is not joined.
        Assert.True(canvas.Press(On(-0.1f, -0.1f), size));
        canvas.Paint(On(0, -0.49f), size);
        canvas.Paint(On(0.1f, -0.1f), size);
        canvas.Lift();
        Look();
        Assert.True(IsOrange(-0.1f, -0.1f) && IsOrange(0.1f, -0.1f));
        Assert.False(IsOrange(0, -0.1f));

        // While the camera still moves, the cat goes by under a mouse that stands still. The paint follows on the cat.
        Assert.True(canvas.Press(On(0, 0.2f), size));
        stage.Pan(new Vector2(0.2f, 0) * stage.Span);
        canvas.Drawn = RigNow();
        canvas.Paint(On(0, 0.2f), size);
        canvas.Lift();
        Look();
        Assert.All((float[])[-0.2f, -0.1f, 0], x => Assert.True(IsOrange(x, 0.2f), $"{x}"));
        Assert.False(IsOrange(0.1f, 0.2f));
        context.Art.Dispose();

        Rig RigNow() => Rig.Build(stage.Pose, stage.Yaw, stage.Shown, new RigView(new Vector2(side), stage.Span / side, 0.011f, 0.026f, 0) { Centre = stage.Centre });
    });
}
