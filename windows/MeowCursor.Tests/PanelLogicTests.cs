using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Core.Text;

namespace MeowCursor.Tests;

public class PanelLogicTests
{
    [Fact]
    public void Text_can_be_read_whatever_colours_the_cat_has()
    {
        var random = new Random(3);
        string Hex()
        {
            double Pick(params double[] fixedOnes) => random.Next(fixedOnes.Length + 1) is var i && i < fixedOnes.Length ? fixedOnes[i] : random.NextDouble();
            return new Hsb(random.NextDouble(), Pick(0, 1), Pick(0, 1)).Hex;
        }
        var cats = CoatTemplates.All.Concat(Enumerable.Range(0, 4000).Select(i =>
        {
            string light = Hex(), main = i % 5 == 0 ? light : Hex();
            return CoatTemplates.FirstPick with { Colors = new Dictionary<string, string> { ["base"] = light, ["main"] = main }, Yarn = i % 7 == 0 ? main : Hex() };
        }));
        foreach (var cat in cats)
        {
            foreach (var dark in new[] { false, true })
            {
                var t = new PanelTheme(cat, dark);
                var who = $"{cat.Colors["base"]} {cat.Colors["main"]} {cat.Yarn} dark={dark}";
                Assert.True(PanelTheme.Luminance(t.Page) > 0.18f != dark, who);
                Check(PanelTheme.Contrast(t.Ink, t.Page), 7, "ink", who);
                Check(PanelTheme.Contrast(t.Soft, t.Page), 4.5f, "soft", who);
                Check(PanelTheme.Contrast(t.OnKnit, t.Knit), 4.5f, "on knit", who);
                Check(PanelTheme.Contrast(t.OnBand, t.Band), 4.5f, "on band", who);
                Check(PanelTheme.Contrast(t.OnSolid, t.Solid), 4.5f, "on solid", who);
                Check(PanelTheme.Contrast(t.Solid, t.Page), dark ? 3 : 1.8f, "solid", who);
                Check(Math.Max(PanelTheme.Contrast(t.YarnEdge, t.Page), PanelTheme.Contrast(t.Yarn, t.Page)), 2.9f, "yarn", who);
            }
        }

        static void Check(float got, float goal, string what, string who) => Assert.True(got >= goal * 0.98f, $"{what}: {got:0.00}, wanted {goal}, {who}");
    }

    [Theory]
    [InlineData("#4A4041")]
    [InlineData("#000000")]
    [InlineData("#FFFFFF")]
    [InlineData("#12AB9F")]
    public void Colours_survive_the_sliders(string hex) => Assert.Equal(hex, Hsb.FromHex(hex).Hex);

    [Fact]
    public void Everything_shown_has_a_translation()
    {
        foreach (var language in Languages.All)
        {
            var table = Texts.Table(language);
            Assert.All(PanelMotion.Rows, r => Assert.Contains($"row.{r.Id}", table.Keys));
            Assert.All(PanelMotion.Rows.SelectMany(r => r.Actions), a => Assert.True(table.ContainsKey($"action.{a.Mode.Name()}") && table.ContainsKey($"trigger.{a.Mode.Name()}"), a.Mode.Name()));
            Assert.All(PanelPreset.All, p => Assert.Contains($"preset.{p.Id}", table.Keys));
            Assert.All(Physique.Fields, f => Assert.True(table.ContainsKey($"shape.{f.Id}") && table.ContainsKey($"shape.group.{f.Group}"), f.Id));
            Assert.All(CoatTemplates.All, c => Assert.Contains($"coat.{c.Id}", table.Keys));
            foreach (var swatch in CoatTemplates.All.SelectMany(c => c.Swatches()).Distinct())
            {
                Assert.Contains($"swatch.{swatch}", table.Keys);
                Assert.All(CatPalette.For(swatch), t => Assert.True(table.ContainsKey($"color.{t.Name}") && CoatParts.IsHex(t.Hex), t.Name));
            }
            Assert.All(CoatTemplates.All.SelectMany(c => c.Groups()).Distinct(), g => Assert.Contains($"marking.{g}", table.Keys));
        }
    }

    [Fact]
    public void Presets_change_only_what_they_name()
    {
        var home = new Physique { Ear = 1.3f, Eye = 0.8f };
        var chubby = PanelPreset.All.First(p => p.Id == "chubby").On(home);
        Assert.Equal((1.3f, 0.8f, 1.5f), (chubby.Ear, chubby.Eye, chubby.Girth));
    }

    [Theory]
    [InlineData("min")]
    [InlineData("std")]
    [InlineData("max")]
    public void The_large_cat_never_leaves_its_place(string body)
    {
        var shape = Golden.GoldenBodies.Named(body);
        var stage = new PanelStage(CoatTemplates.FirstPick with { Physique = shape });
        foreach (var action in PanelMotion.Rows.SelectMany(r => r.Actions))
        {
            stage.Play(action.Mode);
            for (var i = 0; i < 60 * (action.Length + 0.5f); i++)
            {
                stage.Step(1 / 60f);
                var reach = default(Reach).With(stage.Shown, stage.Pose, stage.Time);
                var f = stage.Frame;
                Assert.True(f.Foot - reach.Top * f.Unit >= 33.5f && f.Foot + reach.Low * f.Unit <= 362.5f && reach.Side * f.Unit <= Framing.Side / 2, $"{body} {action.Mode} at step {i}");
            }
            Assert.Null(stage.Playing);
        }
    }

    [Fact]
    public void The_large_cat_turns_grows_and_sleeps()
    {
        var stage = new PanelStage(CoatTemplates.FirstPick);
        stage.TurnTo(PanelFacing.Back);
        for (var i = 0; i < 120; i++) stage.Step(1 / 60f);
        Assert.Equal(PanelFacing.Back, stage.Facing);
        Assert.False(stage.IsLively);

        stage.Coat = stage.Coat with { Physique = new Physique { Head = 1.3f } };
        stage.Step(1 / 60f);
        Assert.InRange(stage.Shape.Head, 1.01f, 1.29f);
        Assert.True(stage.IsLively);
        for (var i = 0; i < 120; i++) stage.Step(1 / 60f);
        Assert.Equal(1.3f, stage.Shape.Head);

        stage.Asleep = true;
        stage.Step(1);
        Assert.Equal(EffectKind.Zzz, stage.Effect!.Value.Kind);

        stage.Grab();
        stage.Drag(0.5f, 0.01f);
        stage.Release(stopped: false);
        var before = stage.Yaw;
        stage.Step(1 / 60f);
        Assert.NotEqual(before, stage.Yaw);
    }
}
