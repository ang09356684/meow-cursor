using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using static MeowCursor.Core.Motion.Maths;

namespace MeowCursor.Core.Panel;

/// <summary>The large cat as something to paint on: it stands still, and the camera can go closer.</summary>
public sealed partial class PanelStage
{
    /// <summary>In a close look the canvas leaves this much to the name above it and to the buttons below it, in points of <see cref="Framing.Side"/>.</summary>
    public const float Lid = 16, Trim = 34;

    private const float SampleSeconds = 1.2f;

    private PaintBrush? brush;
    private float near;
    private (Vector2 At, float Span) close = (new Vector2(0, 0.5f), 1);

    /// <summary>Null while nobody paints.</summary>
    public PaintBrush? Brush
    {
        get => brush;
        set
        {
            if (value == brush) return;
            var before = brush;
            brush = value;
            if (value is null != before is null)
            {
                Blend();
                Playing = null;
                clock = 0;
                Wet = [];
                Past = [];
            }
            else if (value!.Size != before!.Size)
            {
                Sample = SampleSeconds;
            }
            Changed?.Invoke();
        }
    }

    /// <summary>The stroke that is still being painted. Only the large cat has it.</summary>
    public IReadOnlyList<CoatShape> Wet { get; set; } = [];

    /// <summary>What was painted before each change, the newest one last.</summary>
    public IReadOnlyList<IReadOnlyList<CoatShape>> Past { get; private set; } = [];

    /// <summary>So many seconds the size of the brush is still shown in the middle.</summary>
    public float Sample { get; private set; }

    /// <summary>Only a part of the cat is in the picture.</summary>
    public bool IsCloseUp => brush is { Look: not PaintLook.Whole };

    /// <summary>How much of the world is in the picture, and its middle.</summary>
    public float Span => Lerp(Frame.Span, close.Span, near);
    public Vector2 Centre => Vector2.Lerp(Frame.Centre, close.At, near);

    private bool IsZooming => near is > 0 and < 1;

    public void Remember(IReadOnlyList<CoatShape> before)
    {
        Past = [.. Past, before];
        Changed?.Invoke();
    }

    /// <summary>Takes the newest one off, or gives null when there is none.</summary>
    public IReadOnlyList<CoatShape>? TakeBack()
    {
        if (Past.Count == 0) return null;
        var last = Past[^1];
        Past = Past.SkipLast(1).ToList();
        return last;
    }

    /// <summary>Stops turning, so the brush stays where it is.</summary>
    public void Hold() => (spin, aim) = (0, null);

    private void Zoom(float dt)
    {
        Sample = Math.Max(0, Sample - dt);
        var look = brush?.Look ?? PaintLook.Whole;
        if (look != PaintLook.Whole)
        {
            var goal = LookAt(look);
            var k = near < 0.01f ? 1 : 1 - MathF.Exp(-dt * 12);
            close = (Vector2.Lerp(close.At, goal.At, k), Lerp(close.Span, goal.Span, k));
        }
        float end = look == PaintLook.Whole ? 0 : 1;
        near = MathF.Abs(end - near) < 0.002f ? end : Lerp(near, end, 1 - MathF.Exp(-dt * 11));
    }

    private (Vector2 At, float Span) LookAt(PaintLook look)
    {
        var rig = Rig.Build(Pose, Yaw, Shown, new RigView(Vector2.One, 1, 0, 0, 0));
        var head = Math.Max(1, Shape.Head);
        var (at, span) = look == PaintLook.Head
            ? (rig.HeadScreen + new Vector2(0, 0.06f * head), 0.86f * head)
            : (rig.OnScreen(7) - new Vector2(0, 0.07f), 1.02f * Math.Max(1, Math.Max(Shape.Girth, Shape.Length)));
        return (at - new Vector2(0, (Trim - Lid) / 2 / Framing.Side * span), span);
    }
}
