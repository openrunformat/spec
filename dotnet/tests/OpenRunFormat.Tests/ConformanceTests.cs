using System.Text.Json;
using OpenRunFormat.Meta;
using OpenRunFormat.Setup;
using Json.Schema;

namespace OpenRunFormat.Tests;

public class ConformanceTests
{
    private static readonly Lazy<JsonSchema> RunlogSchema = new(() =>
        JsonSchema.FromText(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema", "runlog.schema.json"))));

    private static readonly Lazy<JsonSchema> RunmetaSchema = new(() =>
        JsonSchema.FromText(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema", "runmeta.schema.json"))));

    private static readonly Lazy<JsonSchema> RunsetupSchema = new(() =>
        JsonSchema.FromText(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema", "runsetup.schema.json"))));

    private static string Root => Path.Combine(AppContext.BaseDirectory, "conformance");

    public static IEnumerable<TheoryDataRow<string>> ValidFiles() => Files("valid", f => f.Contains(".runlog"));
    public static IEnumerable<TheoryDataRow<string>> InvalidFiles() => Files("invalid", f => f.Contains(".runlog"));
    // Files named "*-malformed-ignored" test that a reader ignores a malformed optional field: they are valid for a reader
    // but are not what a writer may produce, so they are not checked against the schema.
    public static IEnumerable<TheoryDataRow<string>> ValidJsonlFiles() =>
        Files("valid", f => f.EndsWith(".runlog.jsonl") && !f.Contains("-malformed-ignored"));

    private static IEnumerable<TheoryDataRow<string>> Files(string dir, Func<string, bool> filter)
    {
        var path = Path.Combine(Root, dir);
        var files = Directory.Exists(path) ? Directory.GetFiles(path).Where(f => !f.EndsWith(".expected.json") && filter(f)) : [];
        var any = false;
        foreach (var f in files.OrderBy(f => f, StringComparer.Ordinal)) { any = true; yield return new TheoryDataRow<string>(Path.GetFileName(f)); }
        if (!any) yield return new TheoryDataRow<string>("<no conformance files found>");
    }

    [Theory]
    [MemberData(nameof(ValidFiles))]
    public void Valid_file_reads_as_expected(string name)
    {
        var path = Path.Combine(Root, "valid", name);
        var expected = JsonDocument.Parse(File.ReadAllText(path[..path.IndexOf(".runlog", StringComparison.Ordinal)] + ".expected.json")).RootElement;

        var doc = Runlog.Read(path);

        Assert.Equal(expected.GetProperty("complete").GetBoolean(), doc.Complete);
        var expectTrailing = expected.TryGetProperty("trailingContent", out var tc) && tc.GetBoolean();
        Assert.Equal(expectTrailing, doc.HasTrailingContent);
        Assert.Equal(expected.GetProperty("segments").GetInt32(), doc.Segments.Count);
        Assert.Equal(expected.GetProperty("kind").GetString(), doc.Header.Provenance.Kind.ToString().ToLowerInvariant());
        var channels = expected.GetProperty("channels");
        Assert.Equal(channels.EnumerateObject().Count(), doc.Channels.Count);
        foreach (var c in channels.EnumerateObject())
        {
            var data = doc.Channels[c.Name];
            // A channel entry is a sample count, or an object { "n", "times"?, "values"? }.
            if (c.Value.ValueKind == JsonValueKind.Number)
            {
                Assert.Equal(c.Value.GetInt32(), data.Values.Length);
                continue;
            }
            Assert.Equal(c.Value.GetProperty("n").GetInt32(), data.Values.Length);
            Assert.Equal(data.Times.Length, data.Values.Length);
            if (c.Value.TryGetProperty("times", out var times))
                Assert.Equal(times.EnumerateArray().Select(x => x.GetInt64()).ToArray(), data.Times);
            if (c.Value.TryGetProperty("values", out var values))
            {
                var exp = values.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Null ? double.NaN : x.GetDouble()).ToArray();
                Assert.Equal(exp.Length, data.Values.Length);
                for (int i = 0; i < exp.Length; i++)
                    Assert.True(exp[i].Equals(data.Values[i]), $"{name} channel {c.Name} value {i}: expected {exp[i]}, got {data.Values[i]}.");
            }
        }
        if (expected.TryGetProperty("end", out var end))
        {
            Assert.NotNull(doc.End);
            Assert.Equal(end.GetProperty("dur").GetInt64(), doc.End!.DurationNs);
            Assert.Equal(end.GetProperty("n").GetInt64(), doc.End.Samples);
        }
        else Assert.Null(doc.End);
        if (expected.TryGetProperty("derivedFrom", out var df))
        {
            if (df.ValueKind == JsonValueKind.Null) Assert.Null(doc.Header.DerivedFrom);
            else
            {
                Assert.NotNull(doc.Header.DerivedFrom);
                Assert.Equal(df.GetProperty("id").GetString(), doc.Header.DerivedFrom!.Id);
                Assert.Equal(df.GetProperty("s").GetInt64(), doc.Header.DerivedFrom.S);
                Assert.Equal(df.GetProperty("e").GetInt64(), doc.Header.DerivedFrom.E);
            }
        }
        if (expected.TryGetProperty("personal", out var ep))
        {
            // Channels that are personal data (spec 1.5): a driver_ id or "personal": true.
            var exp = ep.EnumerateArray().Select(x => x.GetString()!).Order(StringComparer.Ordinal).ToArray();
            var got = doc.Channels.Values.Where(c => ChannelIds.IsPersonal(c.Def)).Select(c => c.Def.Id)
                .Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(exp, got);
        }
        if (expected.TryGetProperty("course", out var ec))
        {
            Assert.NotNull(doc.Course);
            static string? S(JsonElement e, string n) => e.GetProperty(n).GetString();
            Assert.Equal(S(ec, "circuit"), doc.Course!.CircuitRef);
            Assert.Equal(S(ec, "variant"), doc.Course.Variant);
            Assert.Equal(S(ec, "circuitUid"), doc.Course.CircuitUid?.ToString("D"));
            Assert.Equal(S(ec, "variantUid"), doc.Course.VariantUid?.ToString("D"));
            Assert.Equal(S(ec, "gates"), doc.Course.Gates);
            Assert.Equal(ec.GetProperty("circuitIdValid").GetBoolean(), CircuitId.TryFromCourse(doc.Course, out _));
        }
    }

    public static IEnumerable<TheoryDataRow<string>> ValidRunmetaFiles() => FilesIn(Path.Combine("runmeta", "valid"), "*.runmeta");

    // Files named "*-ignored" hold a malformed optional field that a reader ignores; a writer must not produce them.
    public static IEnumerable<TheoryDataRow<string>> SchemaValidRunmetaFiles() =>
        FilesIn(Path.Combine("runmeta", "valid"), "*.runmeta", f => !f.Contains("-ignored"));

    public static IEnumerable<TheoryDataRow<string>> ValidRunsetupFiles() => FilesIn(Path.Combine("runsetup", "valid"), "*.runsetup");
    public static IEnumerable<TheoryDataRow<string>> InvalidRunsetupFiles() => FilesIn(Path.Combine("runsetup", "invalid"), "*.runsetup");

    private static IEnumerable<TheoryDataRow<string>> FilesIn(string dir, string pattern, Func<string, bool>? filter = null)
    {
        var path = Path.Combine(Root, dir);
        var files = Directory.Exists(path) ? Directory.GetFiles(path, pattern).Where(filter ?? (_ => true)) : [];
        var any = false;
        foreach (var f in files.OrderBy(f => f, StringComparer.Ordinal)) { any = true; yield return new TheoryDataRow<string>(Path.GetFileName(f)); }
        if (!any) yield return new TheoryDataRow<string>("<no conformance files found>");
    }

    [Theory]
    [MemberData(nameof(ValidRunmetaFiles))]
    public void Runmeta_valid_cumple_expected(string name)
    {
        var path = Path.Combine(Root, "runmeta", "valid", name);
        var expected = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(path, ".expected.json"))).RootElement;

        var meta = RunMetaFile.Read(path);

        if (expected.TryGetProperty("drivers", out var ed)) Assert.Equal(ed.GetInt32(), meta.Drivers.Count);
        if (expected.TryGetProperty("parameters", out var ep)) Assert.Equal(ep.GetInt32(), meta.Parameters.Count);
        if (expected.TryGetProperty("setupKeys", out var ek)) Assert.Equal(ek.GetInt32(), meta.Setup[0].Values.Count);
        if (expected.TryGetProperty("conditions", out var ec)) Assert.Equal(ec.GetInt32(), meta.Conditions.Count);
    }

    [Theory]
    [MemberData(nameof(SchemaValidRunmetaFiles))]
    public void Runmeta_valid_cumple_el_esquema(string name)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "runmeta", "valid", name)));
        Assert.True(RunmetaSchema.Value.Evaluate(json.RootElement).IsValid, $"{name} does not match the schema.");
    }

    [Theory]
    [MemberData(nameof(ValidRunsetupFiles))]
    public void Runsetup_valid_cumple_expected_y_esquema(string name)
    {
        var path = Path.Combine(Root, "runsetup", "valid", name);
        var expected = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(path, ".expected.json"))).RootElement;

        var setup = RunSetupFile.Read(path);

        Assert.Equal(expected.GetProperty("kind").GetString(), setup.Kind.ToString().ToLowerInvariant());
        Assert.Equal(expected.GetProperty("parameters").GetInt32(), setup.Parameters.Count);
        Assert.Equal(expected.GetProperty("values").GetInt32(), setup.Values?.Count ?? 0);
        if (expected.TryGetProperty("operations", out var eo)) Assert.Equal(eo.GetInt32(), setup.Operations.Count);
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        Assert.True(RunsetupSchema.Value.Evaluate(json.RootElement).IsValid, $"{name} does not match the schema.");
    }

    [Theory]
    [MemberData(nameof(InvalidRunsetupFiles))]
    public void Runsetup_invalid_se_rechaza(string name)
    {
        var path = Path.Combine(Root, "runsetup", "invalid", name);
        Assert.Throws<FormatException>(() => RunSetupFile.Read(path));
    }

    public static IEnumerable<TheoryDataRow<string>> ComposeCases()
    {
        var path = Path.Combine(Root, "compose");
        IEnumerable<string> cases = Directory.Exists(path)
            ? Directory.GetDirectories(path).Select(d => Path.GetFileName(d)).OrderBy(d => d, StringComparer.Ordinal)
            : [];
        var any = false;
        foreach (var c in cases) { any = true; yield return new TheoryDataRow<string>(c); }
        if (!any) yield return new TheoryDataRow<string>("<no conformance files found>");
    }

    // base.runsetup composed with mod-1.runsetup, mod-2.runsetup... in order gives expected.json (SPEC §9, §11.5).
    [Theory]
    [MemberData(nameof(ComposeCases))]
    public void Composicion_cumple_expected(string name)
    {
        var dir = Path.Combine(Root, "compose", name);
        var mods = Enumerable.Range(1, int.MaxValue - 1)
            .Select(i => Path.Combine(dir, $"mod-{i}.runsetup"))
            .TakeWhile(File.Exists)
            .ToList();
        Assert.NotEmpty(mods);
        foreach (var f in mods.Prepend(Path.Combine(dir, "base.runsetup")))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(f));
            Assert.True(RunsetupSchema.Value.Evaluate(json.RootElement).IsValid, $"{name}/{Path.GetFileName(f)} does not match the schema.");
        }
        var expected = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "expected.json"))).RootElement;

        var composed = RunSetupComposer.Compose(RunSetupFile.Read(Path.Combine(dir, "base.runsetup")), mods.Select(RunSetupFile.Read));

        var exp = expected.GetProperty("parameters").EnumerateArray().Select(p =>
            (p.GetProperty("key").GetString()!,
             p.GetProperty("positions").ValueKind == JsonValueKind.Null
                ? null
                : string.Join(",", p.GetProperty("positions").EnumerateArray().Select(x => x.GetString())))).ToList();
        var got = composed.Parameters.Select(p => (p.Key, p.Positions is null ? null : string.Join(",", p.Positions))).ToList();
        Assert.Equal(exp, got);
        var ways = expected.GetProperty("damperWays");
        Assert.Equal(new DamperWays(ways.GetProperty("front").GetInt32(), ways.GetProperty("rear").GetInt32()), composed.DamperWays);
        Assert.Equal(expected.GetProperty("warnings").GetInt32(), composed.Warnings.Count);
    }

    [Theory]
    [InlineData("""{"orf":"1.3","kind":"template","name":{"en":"A"}}""")]
    [InlineData("""{"orf":"1.3","kind":"setup","name":{"en":"A"}}""")]
    [InlineData("""{"orf":"1.3","kind":"profile","name":{"en":"A"},"values":{}}""")]
    [InlineData("""{"orf":"1.3","kind":"setup","name":{},"values":{}}""")]
    [InlineData("""{"orf":"1.3","kind":"setup","name":{"en":"A"},"values":{},"damperWays":{"front":5,"rear":0}}""")]
    [InlineData("""{"orf":"1.3","kind":"modification","id":"m","version":1,"name":{"en":"A"},"operations":[{"op":"rename","key":"x"}]}""")]
    [InlineData("""{"orf":"1.3","kind":"template","id":"t","version":1,"name":{"en":"A"},"parameters":{"x-a":{}}}""")]
    [InlineData("""{"orf":"1.3","kind":"template","id":"t","version":1,"name":{"en":"A"},"parameters":{"x-a":null}}""")]
    [InlineData("""{"orf":"1.3","kind":"modification","id":"m","version":1,"name":{"en":"A"},"operations":[{"op":"add","key":"x-a"}]}""")]
    [InlineData("""{"orf":"1.3","kind":"modification","id":"m","version":1,"name":{"en":"A"},"operations":[{"op":"change","key":"x-a"}]}""")]
    [InlineData("""{"orf":"1.3","kind":"template","id":"t","version":1,"name":{"en":"A"},"parameters":{"x-a":{"name":{"en":"A"},"type":"choice","scope":"single"}}}""")]
    [InlineData("""{"orf":"1.3","kind":"template","id":"t","version":1,"name":{"en":"A"},"parameters":{"x-a":{"name":{"en":"A"},"type":"choice","scope":"single","choices":[]}}}""")]
    [InlineData("""{"orf":"1.3","kind":"template","id":"t","version":1,"name":{"en":"A"},"parameters":{"x-a":{"name":{"en":"A"},"type":"integer","scope":"single","precision":1}}}""")]
    [InlineData("""{"orf":"1.3","kind":"modification","id":"m","version":1,"name":{"en":"A"},"operations":[{"op":"add","key":"x-a","description":{"name":{"en":"A"},"type":"text","scope":"single","precision":0}}]}""")]
    public void Esquema_runsetup_rechaza_ficheros_mal_formados(string text)
    {
        using var json = JsonDocument.Parse(text);
        Assert.False(RunsetupSchema.Value.Evaluate(json.RootElement).IsValid);
    }

    [Theory]
    [InlineData("""{"x-a":{"name":{"en":"A"},"type":"choice","scope":"single"}}""")]
    [InlineData("""{"x-a":{"name":{"en":"A"},"type":"choice","scope":"single","choices":[]}}""")]
    [InlineData("""{"x-a":{"name":{"en":"A"},"type":"text","scope":"single","precision":2}}""")]
    public void Esquema_runmeta_rechaza_descripciones_mal_formadas(string parameters)
    {
        using var json = JsonDocument.Parse(
            $$"""{"orf":"1.3","id":"r","runlogSha256":"{{new string('0', 64)}}","parameters":{{parameters}}}""");
        Assert.False(RunmetaSchema.Value.Evaluate(json.RootElement).IsValid);
    }

    [Fact]
    public void Esquema_runmeta_acepta_descripciones_correctas()
    {
        using var json = JsonDocument.Parse(
            "{\"orf\":\"1.3\",\"id\":\"r\",\"runlogSha256\":\"" + new string('0', 64) + "\",\"parameters\":" + """
            {"x-a":{"name":{"en":"A"},"type":"choice","scope":"single","choices":[{"id":"a","name":{"en":"A"}}]},
             "x-b":{"name":{"en":"B"},"type":"decimal","scope":"axle","precision":2}}}
            """);
        Assert.True(RunmetaSchema.Value.Evaluate(json.RootElement).IsValid);
    }

    [Theory]
    [InlineData("""[{"s":0,"e":10,"track":"slippery","source":"declared"}]""")]
    [InlineData("""[{"s":0,"e":10,"track":"dry"}]""")]
    [InlineData("""[{"s":0,"e":10,"source":"declared"}]""")]
    [InlineData("""[{"s":0,"e":10,"track":"dry","source":"declared","light":"dawn"}]""")]
    [InlineData("""[{"s":0,"e":10,"track":"dry","source":"declared","airTemp":"20"}]""")]
    public void Esquema_runmeta_rechaza_conditions_mal_formadas(string conditions)
    {
        using var json = JsonDocument.Parse(
            $$"""{"orf":"1.4","id":"r","runlogSha256":"{{new string('0', 64)}}","conditions":{{conditions}}}""");
        Assert.False(RunmetaSchema.Value.Evaluate(json.RootElement).IsValid);
    }

    [Theory]
    [MemberData(nameof(InvalidFiles))]
    public void Invalid_file_is_rejected(string name)
    {
        var path = Path.Combine(Root, "invalid", name);
        Assert.Throws<FormatException>(() => Runlog.Read(path));
    }

    [Theory]
    [MemberData(nameof(ValidJsonlFiles))]
    public void Valid_files_match_json_schema(string name)
    {
        var schema = RunlogSchema.Value;
        var text = File.ReadAllText(Path.Combine(Root, "valid", name));
        var all = text.Split('\n');
        // A file cut in the middle of a line (no final LF) has a last line that is not JSON by design.
        var lines = (text.EndsWith('\n') ? all : all[..^1]).Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();
        Assert.NotEmpty(lines);
        for (int i = 0; i < lines.Length; i++)
        {
            using var json = JsonDocument.Parse(lines[i]);
            var result = schema.Evaluate(json.RootElement);
            Assert.True(result.IsValid, $"{name} line {i + 1} does not match the schema.");
        }
    }

    [Fact]
    public void Conformance_files_are_present()
    {
        Assert.True(Directory.Exists(Path.Combine(Root, "valid")));
        Assert.True(Directory.GetFiles(Path.Combine(Root, "valid"), "*.runlog*").Length >= 13);
        Assert.True(Directory.GetFiles(Path.Combine(Root, "invalid")).Length >= 19);
    }

    [Theory]
    [InlineData("""{"k":"h","orf":"1.0","utc":0,"id":"x","kind":"imaginary"}""")]
    [InlineData("""{"k":"h","orf":"1.2","utc":0,"id":"x","kind":"real","derivedFrom":{"id":"","s":0,"e":1}}""")]
    [InlineData("""{"k":"h","orf":"1.2","utc":0,"id":"x","kind":"real","derivedFrom":{"id":"a","s":0}}""")]
    [InlineData("""{"k":"d","ch":"speed","t0":0}""")]
    [InlineData("""{"k":"ch","id":"speed","unit":"m/s","hz":0}""")]
    [InlineData("""{"k":"seg","kind":"lap","s":0,"e":1}""")]
    public void Schema_rejects_malformed_records(string line)
    {
        using var json = JsonDocument.Parse(line);
        Assert.False(RunlogSchema.Value.Evaluate(json.RootElement).IsValid);
    }
}
