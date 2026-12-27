using MeowCursor.Core.Coats;

namespace MeowCursor.Core.Panel;

/// <summary>The large cat as something to paint on: it stands still.</summary>
public sealed partial class PanelStage
{
    private const float SampleSeconds = 1.2f;

    private PaintBrush? brush;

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
                if (value is null) See(PanelLook.Whole);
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
}
