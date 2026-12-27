using System.Numerics;
using MeowCursor.Core.Motion;

namespace MeowCursor.Core.Panel;

/// <summary>Going closer to the large cat, on every page and also while painting. The farthest is always the whole cat.</summary>
public sealed partial class PanelStage
{
    private PanelLens lens = new();
    private Vector2 seen;

    /// <summary>What is looked at. Null after zooming or moving by hand.</summary>
    public PanelLook? Look { get; private set; } = PanelLook.Whole;

    /// <summary>It cannot get any closer.</summary>
    public bool IsClosest { get; private set; }

    /// <summary>Only a part of the cat is in the picture, also on the way back to the whole cat.</summary>
    public bool IsCloseUp => Look != PanelLook.Whole || lens.Scale > 1;

    /// <summary>How much of the world is in the picture, and its middle.</summary>
    public float Span => Frame.Span / lens.Scale;
    public Vector2 Centre => lens.Scale > 1 ? seen : Frame.Centre;

    /// <summary>Closer or farther away. What is under the pointer stays there.</summary>
    /// <param name="by">How many times larger.</param>
    /// <param name="at">A place on the canvas, seen from its middle, y up; 1 is the width of the canvas. Missing means the middle of what can be seen.</param>
    public void Zoom(float by, Vector2? at = null)
    {
        var spot = at ?? PanelLens.Middle;
        lens = lens.Holding(Centre + spot * Span, spot, Bones(), Yaw).To(lens.Goal * by);
        Track(null);
    }

    /// <summary>In a close look: moves the camera, in units.</summary>
    public void Pan(Vector2 by)
    {
        if (lens.Goal <= 1) return;
        lens = lens.Holding(Centre + by, Vector2.Zero, Bones(), Yaw);
        Track(null);
    }

    public void See(PanelLook look)
    {
        if (look == PanelLook.Whole)
        {
            lens = lens.To(1);
            Track(look);
            return;
        }
        var was = Centre;
        var head = Math.Max(1, Shape.Head);
        lens = look == PanelLook.Head
            ? lens.LookingAt(9, 0.06f * head).To(Frame.Span / (0.86f * head))
            : lens.LookingAt(7, -0.07f).To(Frame.Span / (1.02f * Math.Max(1, Math.Max(Shape.Girth, Shape.Length))));
        lens = lens with { Slip = was - lens.CentreFor(Bones(), Yaw, Span) };   // from where the camera is now
        Track(look);
    }

    /// <summary>The cat turns around what is in the middle, not around the place that was zoomed last. Head and body are in the middle anyway.</summary>
    private void Recentre()
    {
        if (Look is null) lens = lens.Holding(Centre, Vector2.Zero, Bones(), Yaw);
    }

    private void MoveLens(float dt)
    {
        var was = IsCloseUp;
        lens = lens.Step(dt);
        Gaze();
        if (IsCloseUp != was) Changed?.Invoke();
    }

    private void Track(PanelLook? look)
    {
        var (now, closest) = (lens.Goal == 1 ? PanelLook.Whole : look, lens.Goal == PanelLens.Most);
        Gaze();
        if ((now, closest) == (Look, IsClosest)) return;
        (Look, IsClosest) = (now, closest);
        Changed?.Invoke();
    }

    /// <summary>The middle of the picture. Never beside the cat, and on the way back to the whole cat it ends exactly where that is.</summary>
    private void Gaze()
    {
        if (lens.Scale <= 1) return;
        var wanted = lens.CentreFor(Bones(), Yaw, Span) + lens.Slip;
        float room = (Frame.Span - Span) / 2, edge = Span / Framing.Side * Math.Min(1, lens.Scale - 1);
        seen = new Vector2(
            Math.Clamp(wanted.X, Frame.Centre.X - room, Frame.Centre.X + room),
            Math.Clamp(wanted.Y, Frame.Centre.Y - room - PanelLens.Trim * edge, Frame.Centre.Y + room + PanelLens.Lid * edge));
    }

    private Rig Bones() => Rig.Build(Pose, Yaw, Shown, new RigView(Vector2.One, 1, 0, 0, 0));
}
