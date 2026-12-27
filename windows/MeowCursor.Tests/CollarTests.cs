using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Core.Settings;
using MeowCursor.Drawing;
using MeowCursor.Panel;

namespace MeowCursor.Tests;

/// <summary>Putting a collar on, its colours, taking it off, and that nothing of it is left behind. Port of testCollar.swift.</summary>
public class CollarTests
{
    private const string Red = CoatParts.CollarRed, Green = "#7CC47F", Silver = "#CDD2DA", Blue = "#5B8DD6";

    private static readonly Coat Calico = CoatTemplates.All.First(c => c.Id == "calico");
    private static readonly Coat Dressed = Calico with { Id = "with-a-collar", Collar = Blue, Bell = true };

    private static (string? Collar, bool? Bell, string? BellColor) Worn(UserSettings settings, Coat cat)
    {
        var dressed = settings.Dressed(cat);
        return (dressed.Collar, dressed.Bell, dressed.BellColor);
    }

    [Fact]
    public void A_cat_gets_a_collar_and_a_bell_and_keeps_their_colours()
    {
        var settings = new UserSettings().Wear(Calico, CollarWear.Band);
        Assert.Equal((Red, null, null), Worn(settings, Calico));
        settings = settings.Wear(Calico, CollarWear.Bell).Paint(Calico, "collar", Green);
        Assert.Equal((Green, true, null), Worn(settings, Calico));
        settings = settings.Paint(Calico, "bell", Silver);
        Assert.Equal((Green, true, Silver), Worn(settings, Calico));

        // Nothing is left while it is off, and the colours come back with it.
        settings = settings.Wear(Calico, CollarWear.Off);
        Assert.Equal((null, null, null), Worn(settings, Calico));
        Assert.Equal((Green, null, null), Worn(settings.Wear(Calico, CollarWear.Band), Calico));
        Assert.Equal((Green, true, Silver), Worn(settings.Wear(Calico, CollarWear.Bell), Calico));

        settings = settings.Wear(Calico, CollarWear.Band).Paint(Calico, "collar", null).Paint(Calico, "bell", null);
        Assert.Equal((Red, null, null), Worn(settings, Calico));
        Assert.Empty(settings.Wear(Calico, CollarWear.Off).CoatEdits);   // the same as in the beginning
    }

    [Fact]
    public void Picking_a_colour_puts_the_collar_on()
    {
        Assert.Equal((Green, null, null), Worn(new UserSettings().Paint(Calico, "collar", Green), Calico));
        Assert.Equal((Red, null, null), Worn(new UserSettings().Paint(Calico, "collar", Red), Calico));
        Assert.Empty(new UserSettings().Paint(Calico, "collar", null).CoatEdits);
        Assert.Equal((null, null, null), Worn(new UserSettings().Paint(Calico, "bell", Silver), Calico));
        Assert.Empty(new UserSettings().Paint(Calico, "collar", Green).ResetCoat(Calico).CoatEdits);
    }

    [Fact]
    public void A_collar_that_belongs_to_the_cat_can_be_taken_off_and_put_back()
    {
        Assert.Equal((Blue, true, null), Worn(new UserSettings(), Dressed));
        var off = new UserSettings().Wear(Dressed, CollarWear.Off);
        Assert.Equal((null, null, null), Worn(off, Dressed));
        Assert.Empty(off.Wear(Dressed, CollarWear.Bell).CoatEdits);
        // Other changes leave it alone.
        Assert.Equal((Blue, true, null), Worn(new UserSettings().Paint(Dressed, "eye", Green), Dressed));

        var file = System.Text.Encoding.UTF8.GetString(CatFile.Write(off.Dressed(Dressed)));
        Assert.DoesNotContain("collar", file);
        Assert.DoesNotContain("bell", file);
    }

    [Fact]
    public void It_is_still_there_after_a_restart_and_in_an_exported_file()
    {
        var settings = new UserSettings().Wear(Calico, CollarWear.Bell).Paint(Calico, "collar", Green).Paint(Calico, "bell", Silver);
        var json = SettingsFile.ToJson(settings);
        Assert.Contains("\"wear\": \"bell\"", System.Text.Encoding.UTF8.GetString(json).Replace("\":\"", "\": \""));
        Assert.Equal((Green, true, Silver), Worn(SettingsFile.FromJson(json), Calico));
        var back = CatFile.Read(CatFile.Write(settings.Dressed(Calico)), "x");
        Assert.Equal((Green, true, Silver), (back.Collar, back.Bell, back.BellColor));

        // A file of version 0.3 knows nothing about collars.
        var old = SettingsFile.FromJson("{\"coatEdits\": {\"calico\": {\"colors\": {\"main\": \"#111111\"}}}}"u8);
        Assert.Equal("#111111", old.Dressed(Calico).Colors["main"]);
        Assert.Equal((null, null, null), Worn(old, Calico));

        // One word of a newer version must not cost the user everything else about this cat.
        foreach (var word in (string[])["\"scarf\"", "7", "null", "{\"a\": [1]}", "\"1\""])
        {
            var newer = SettingsFile.FromJson(System.Text.Encoding.UTF8.GetBytes($"{{\"coatEdits\": {{\"calico\": {{\"wear\": {word}, \"colors\": {{\"main\": \"#111111\"}}}}}}}}"));
            Assert.Equal("#111111", newer.Dressed(Calico).Colors["main"]);
            Assert.Null(newer.CoatEdits["calico"].Wear);
        }
    }

    [Fact]
    public void Only_a_cat_with_a_bell_has_a_colour_for_it()
    {
        Assert.Contains("collar", Calico.Swatches());
        Assert.DoesNotContain("bell", Calico.Swatches());
        Assert.DoesNotContain("bell", (Dressed with { Bell = null }).Swatches());
        Assert.Equal("bell", Dressed.Swatches()[^1]);
        Assert.Equal((Red, CoatParts.BellGold), (Calico.ColorOf("collar"), Calico.ColorOf("bell")));
        Assert.Equal(11, CatPalette.For("bell").Count);
        Assert.Equal(11, CatPalette.For("bell").Select(t => t.Hex).Distinct().Count());
    }

    [Fact]
    public void The_brush_never_paints_on_a_collar()
    {
        var stage = new PanelStage(Dressed);
        Assert.Equal(Blue, stage.Shown.Collar);
        stage.Brush = new PaintBrush("main");
        Assert.Null(stage.Shown.Collar);
        stage.Brush = null;
        Assert.Equal(Blue, stage.Shown.Collar);
    }

    private static Rig RigOf(Coat coat, Mode mode = Mode.Sit, float yaw = -0.8f) =>
        Rig.Build(PanelMotion.PoseOf(mode, 1, 1), yaw, coat, new RigView(new Vector2(272), Rig.CanvasSpan / 272, 0.011f, 0.022f, 0));

    [Fact]
    public void A_new_collar_is_another_picture()
    {
        var usual = RigOf(Dressed);
        Assert.Equal(0, RigChange.Between(usual, RigOf(Dressed)));
        foreach (var other in (Coat[])[Calico, Dressed with { Collar = Red }, Dressed with { Bell = null }, Dressed with { BellColor = Silver }])
        {
            Assert.True(float.IsPositiveInfinity(RigChange.Between(usual, RigOf(other))));
            Assert.True(float.IsPositiveInfinity(RigChange.Between(RigOf(other), usual)));
            Assert.NotEqual(PanelArt.LookOf(Dressed), PanelArt.LookOf(other));
        }
        Assert.Equal(PanelArt.LookOf(Dressed with { Bell = null }), PanelArt.LookOf(Dressed with { Bell = null, BellColor = Silver }));   // cannot be seen
    }

    [Fact]
    public void A_face_alone_and_a_ball_have_no_collar()
    {
        var face = RigOf(Dressed);
        Assert.Equal(Rig.UniformCount, face.Uniforms.Length);
        face.KeepOnlyHead();
        var without = RigOf(Calico);
        without.KeepOnlyHead();
        Assert.True(face.AllUniforms.SequenceEqual(without.AllUniforms));

        Assert.Equal(RigOf(Calico, Mode.Roll).Uniforms.Length, RigOf(Dressed, Mode.Roll).Uniforms.Length);
    }

    [Fact]
    public void The_bell_never_sinks_into_the_ground()
    {
        var seen = 0;
        foreach (var mode in Enum.GetValues<Mode>())
        {
            for (var turn = 0; turn < 8; turn++)
            {
                var rig = RigOf(Dressed, mode, turn * MathF.PI / 4);
                if (rig.AllUniforms[55].W < 1.5f) continue;
                var pose = PanelMotion.PoseOf(mode, 1, 1);
                if (MathF.Abs(pose.Roll) > 0.3f || MathF.Abs(pose.Pitch) > 0.3f) continue;   // on its side or on its back
                var bell = rig.InWorld(58);
                Assert.True(bell.Z > rig.AllUniforms[58].W * 0.5f, $"{mode}, turn {turn}: {bell.Z:0.000}");
                Assert.True((bell - rig.InWorld(9)).Length() < 0.4f, $"{mode}, turn {turn}: too far from the head");
                seen++;
            }
        }
        Assert.True(seen > 60, $"only {seen} bells");
    }
}
