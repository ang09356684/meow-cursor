using System.Text.Json;
using System.Text;
using System.Text.Json.Nodes;
using MeowCursor.Core.Coats;
using MeowCursor.Tests.Golden;

namespace MeowCursor.Tests;

/// <summary>The same checks as scripts/check/panel/testShare.swift.</summary>
public class CatFileTests
{
    private static readonly Coat[] Own =
        [CoatFile.Load(Path.Combine(GoldenFiles.Repository, "cats", "momo.json")), CoatFile.Load(Path.Combine(GoldenFiles.Repository, "cats", "juzi.json"))];

    private static Coat Read(byte[] data) => CatFile.Read(data, "x");

    [Fact]
    public void Every_cat_survives_the_way_through_a_file()
    {
        var shared = Directory.GetFiles(Path.Combine(GoldenFiles.Repository, "my-cats"), "*.meowcat").Select(CatFile.Load).ToList();
        Assert.Equal(4, shared.Count);
        foreach (var cat in CoatTemplates.All.Concat(Own).Concat(shared))
        {
            var again = Read(CatFile.Write(cat));
            Assert.Equal(cat.Name, again.Name);
            Assert.Equal(CatFile.Plain(cat), CatFile.Plain(again));
            foreach (var (a, b) in cat.Shapes.Zip(again.Shapes)) Assert.Equal(CoatOutline.Patch(a, Coat.PartIndex(a.Part)), CoatOutline.Patch(b, Coat.PartIndex(b.Part)));
        }
    }

    [Fact]
    public void Keeps_every_value_of_cats_made_on_a_Mac()
    {
        // Reading and writing these four again must not change a single value of their looks.
        foreach (var path in Directory.GetFiles(Path.Combine(GoldenFiles.Repository, "my-cats"), "*.meowcat"))
        {
            var mac = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
            var windows = JsonNode.Parse(CatFile.Write(CatFile.Load(path)))!.AsObject();
            // Belongs to one user or one photo and is left out on purpose: the test below.
            foreach (var key in new[] { "id", "order", "format" })
            {
                mac.Remove(key);
                windows.Remove(key);
            }
            foreach (var shape in mac["shapes"]!.AsArray()) shape!.AsObject().Remove("note");
            Same(mac, windows, Path.GetFileName(path));
        }

        static void Same(JsonNode? a, JsonNode? b, string where)
        {
            switch (a)
            {
                case JsonObject x:
                    Assert.Equal(x.Select(p => p.Key).Order(), Assert.IsType<JsonObject>(b).Select(p => p.Key).Order());
                    foreach (var (key, value) in x) Same(value, b[key], $"{where}/{key}");
                    break;
                case JsonArray x:
                    Assert.Equal(x.Count, Assert.IsType<JsonArray>(b).Count);
                    for (var i = 0; i < x.Count; i++) Same(x[i], b[i], $"{where}/{i}");
                    break;
                default:
                    if (a?.GetValueKind() == System.Text.Json.JsonValueKind.Number) Assert.Equal(a.GetValue<double>(), b!.GetValue<double>(), 5);
                    else Assert.True(a?.ToJsonString() == b?.ToJsonString(), where);
                    break;
            }
        }
    }

    [Fact]
    public void Only_real_groups_can_be_hidden()
    {
        var calico = CoatTemplates.FirstPick;
        var group = calico.Groups()[0];
        var flooded = calico with { Hidden = [group, .. Enumerable.Repeat("a", 100_000), group] };
        var data = JsonSerializer.SerializeToUtf8Bytes(flooded, CoatFile.Options);
        Assert.Equal([group], CatFile.Read(data, "x").Hidden);
    }

    [Fact]
    public void A_file_has_no_notes_numbers_or_order()
    {
        var text = Encoding.UTF8.GetString(CatFile.Write(Own[0]));
        Assert.DoesNotContain("note", text);
        Assert.DoesNotContain(Own[0].Id, text);
        Assert.DoesNotContain("order", text);
        Assert.Contains("\"format\":1", text);
        Assert.Contains("墨墨", text);   // readable, not escaped
    }

    public static TheoryData<string, string> Broken => new()
    {
        { "newer", nameof(CatFileProblem.Newer) }, { "colour", nameof(CatFileProblem.NotACat) }, { "null", nameof(CatFileProblem.NotACat) }, { "main", nameof(CatFileProblem.NotACat) },
        { "point", nameof(CatFileProblem.NotACat) }, { "huge", nameof(CatFileProblem.NotACat) }, { "part", nameof(CatFileProblem.NotACat) }, { "shape colour", nameof(CatFileProblem.NotACat) },
        { "width", nameof(CatFileProblem.NotACat) }, { "many", nameof(CatFileProblem.NotACat) }, { "long", nameof(CatFileProblem.NotACat) }, { "missing", nameof(CatFileProblem.NotACat) },
    };

    [Theory]
    [MemberData(nameof(Broken))]
    public void Refuses_a_broken_file(string what, string problem)
    {
        var json = JsonNode.Parse(CatFile.Write(Own[0]))!.AsObject();
        var shapes = json["shapes"]!.AsArray();
        var shape = shapes[0]!.AsObject();
        switch (what)
        {
            case "newer": json["format"] = 2; break;
            case "colour": json["eye"] = "red"; break;
            case "null": json["eye"] = null; break;
            case "main": json["colors"] = new JsonObject { ["base"] = "#FFFFFF" }; break;
            case "point": shape["pts"] = JsonNode.Parse("[[1],[2,3],[4,5]]"); break;
            case "huge": shape["pts"] = JsonNode.Parse("[[1e30,0],[2,3],[-1e30,5]]"); break;
            case "part": shape["part"] = "wing"; break;
            case "shape colour": shape["color"] = "gold"; break;
            case "width": shape["width"] = 1e9; break;
            case "many": for (var i = 0; i <= CatFile.MaxShapes; i++) shapes.Add(shape.DeepClone()); break;
            case "long": json["name"] = "e" + new string('\u0301', 5000); break;
            case "missing": json.Remove("yarn"); break;
        }
        var error = Assert.Throws<CatFileException>(() => Read(Encoding.UTF8.GetBytes(json.ToJsonString())));
        Assert.Equal(problem, error.Problem.ToString());
    }

    [Fact]
    public void Refuses_what_is_not_a_cat_at_all()
    {
        foreach (var data in new[] { Encoding.UTF8.GetBytes("你好"), [], new byte[CatFile.MaxBytes + 1], "[]"u8.ToArray(), "null"u8.ToArray() })
            Assert.Equal(CatFileProblem.NotACat, Assert.Throws<CatFileException>(() => Read(data)).Problem);
        foreach (var path in new[] { Path.Combine(Path.GetTempPath(), "no such cat.meowcat"), Path.GetTempPath() })
            Assert.Equal(CatFileProblem.Unreadable, Assert.Throws<CatFileException>(() => CatFile.Load(path)).Problem);
    }

    [Fact]
    public void A_file_without_a_name_uses_the_file_name()
    {
        var json = JsonNode.Parse(CatFile.Write(Own[0]))!.AsObject();
        json["name"] = "  ";
        Assert.Equal("小黑", CatFile.Read(Encoding.UTF8.GetBytes(json.ToJsonString()), "小黑").Name);
    }

    [Fact]
    public void Randomly_damaged_files_are_refused_or_can_be_drawn()
    {
        var random = new Random(7);
        var good = CatFile.Write(Own[1]);
        var marks = "0123456789-.,[]{}\"eE"u8.ToArray();
        var usable = 0;
        for (var i = 0; i < 1500; i++)
        {
            var data = (byte[])good.Clone();
            for (var k = random.Next(1, 5); k > 0; k--) data[random.Next(data.Length)] = marks[random.Next(marks.Length)];
            Coat cat;
            try
            {
                cat = Read(data);
            }
            catch (CatFileException)
            {
                continue;
            }
            usable++;
            foreach (var shape in cat.Shapes) Assert.True(CoatOutline.Patch(shape, Coat.PartIndex(shape.Part)).Count < 100_000);
        }
        Assert.InRange(usable, 50, 1499);
    }

    [Theory]
    [InlineData("  麻糬\n", "麻糬")]
    [InlineData("", "?")]
    [InlineData("12345678901234567890", "1234567890123456")]
    [InlineData("👨‍👩‍👧👨‍👩‍👧", "👨‍👩‍👧👨‍👩‍👧")]
    public void Names_are_cleaned(string name, string expected) => Assert.Equal(expected, CatNames.Clean(name, "?"));

    [Fact]
    public void A_collar_from_the_Mac_is_not_lost()
    {
        var plain = CatFile.Plain(CoatTemplates.FirstPick);
        Assert.DoesNotContain("collar", System.Text.Encoding.UTF8.GetString(plain));   // a cat without one has the same file as ever
        byte[] With(string extra) => System.Text.Encoding.UTF8.GetBytes("{" + extra + System.Text.Encoding.UTF8.GetString(plain)[1..]);

        var cat = CatFile.Read(With("\"collar\":\"#E2574C\",\"bell\":true,\"bellColor\":\"#8FB8EE\","), "x");
        Assert.Equal(("#E2574C", true, "#8FB8EE"), (cat.Collar, cat.Bell, cat.BellColor));
        var again = CatFile.Read(CatFile.Write(cat with { Name = "another name" }), "x");
        Assert.Equal(("#E2574C", true, "#8FB8EE"), (again.Collar, again.Bell, again.BellColor));
        Assert.False(CatFile.Plain(cat).AsSpan().SequenceEqual(plain));   // a cat with a collar is another cat

        // It cannot be drawn yet, so a wrong colour is no reason to refuse the cat.
        Assert.Null(CatFile.Read(With("\"collar\":\"red\","), "x").Collar);
        Assert.Null(CatFile.Read(With("\"bellColor\":\"gold\","), "x").BellColor);
        Assert.Null(CatFile.Read(plain, "x").Collar);
        // The Mac refuses a whole file with a colour like this, so it is never written either.
        Assert.True(CatFile.Plain(CoatTemplates.FirstPick with { Collar = "red", BellColor = "gold" }).AsSpan().SequenceEqual(CatFile.Plain(CoatTemplates.FirstPick)));
    }

    [Fact]
    public void A_collar_survives_in_the_library()
    {
        var folder = Path.Combine(Path.GetTempPath(), "MeowCursor.Tests", Guid.NewGuid().ToString("N"));
        try
        {
            var library = new CatLibrary(folder, "first", _ => { });
            var id = library.Bring(CoatTemplates.FirstPick with { Name = "with a collar", Collar = "#E2574C", Bell = true }).Id;
            library.Rename(id, "renamed");
            var cat = new CatLibrary(folder, "first", _ => { }).Find(id)!;
            Assert.Equal(("renamed", "#E2574C", true), (cat.Name, cat.Collar, cat.Bell));

            // Somebody may have changed the file by hand. A colour that is none would be drawn in the colour for mistakes.
            var path = Path.Combine(folder, $"{id}.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("#E2574C", "red"));
            Assert.Null(new CatLibrary(folder, "first", _ => { }).Find(id)!.Collar);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
