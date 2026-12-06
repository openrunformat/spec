using System.Text;
using OpenRunFormat.Json;

namespace OpenRunFormat.Tests;

public class PersonalChannelTests
{
    [Fact]
    public void Writes_and_reads_personal()
    {
        var json = RecordCodec.Encode(new ChannelDef("x-acme-aux1", "bpm", "AUX1", 1, Personal: true));
        Assert.Equal("""{"k":"ch","id":"x-acme-aux1","unit":"bpm","src":"AUX1","hz":1,"personal":true}""", json);
        var back = Assert.IsType<ChannelDef>(RecordCodec.Decode(json));
        Assert.True(back.Personal);
    }

    [Fact]
    public void Without_personal_the_key_is_not_written()
    {
        var json = RecordCodec.Encode(new ChannelDef("speed", "m/s", null, 10));
        Assert.DoesNotContain("personal", json);
        Assert.False(Assert.IsType<ChannelDef>(RecordCodec.Decode(json)).Personal);
    }

    [Fact]
    public void Personal_false_is_read_as_false()
    {
        var back = Assert.IsType<ChannelDef>(RecordCodec.Decode("""{"k":"ch","id":"x-a-b","unit":"","personal":false}"""));
        Assert.False(back.Personal);
    }

    [Theory]
    [InlineData("\"yes\"")]
    [InlineData("\"true\"")]
    [InlineData("1")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void Malformed_personal_is_ignored(string value)
    {
        var json = $$"""{"k":"ch","id":"x-a-b","unit":"bpm","hz":1,"personal":{{value}}}""";
        var back = Assert.IsType<ChannelDef>(RecordCodec.Decode(json));
        Assert.False(back.Personal);
        Assert.Equal("x-a-b", back.Id);
        Assert.Equal(1, back.Hz);
    }

    [Theory]
    [InlineData(ChannelIds.DriverHeartRate, true)]
    [InlineData(ChannelIds.DriverRrInterval, true)]
    [InlineData(ChannelIds.DriverCoreTemp, true)]
    [InlineData(ChannelIds.DriverSkinTemp, true)]
    [InlineData(ChannelIds.DriverSpo2, true)]
    [InlineData(ChannelIds.DriverRespirationRate, true)]
    [InlineData("driver_future_channel", true)]
    [InlineData("Driver_heart_rate", false)]
    [InlineData("driver", false)]
    [InlineData("x-acme-driver_heart_rate", false)]
    [InlineData("speed", false)]
    [InlineData("", false)]
    public void IsPersonal_by_id(string id, bool expected) => Assert.Equal(expected, ChannelIds.IsPersonal(id));

    [Fact]
    public void IsPersonal_of_a_definition()
    {
        Assert.True(ChannelIds.IsPersonal(new ChannelDef("x-acme-aux1", "bpm", null, 1, Personal: true)));
        Assert.True(ChannelIds.IsPersonal(new ChannelDef(ChannelIds.DriverHeartRate, "bpm", null, 1, Personal: false)));
        Assert.False(ChannelIds.IsPersonal(new ChannelDef("x-acme-aux1", "bpm", null, 1)));
        Assert.Throws<ArgumentNullException>(() => ChannelIds.IsPersonal((string)null!));
        Assert.Throws<ArgumentNullException>(() => ChannelIds.IsPersonal((ChannelDef)null!));
    }

    [Fact]
    public void Runlog_round_trip_keeps_personal()
    {
        var header = new RunHeader("1.5", 1_700_000_000_000_000_000, null, "r1", null,
            new Provenance(SourceKind.Synthetic, null, null, null, [], null), new Dictionary<string, string>());
        var ms = new MemoryStream();
        using (var w = new RunlogWriter(ms, header, new RunlogWriterOptions(Compress: false)))
        {
            w.DefineChannel(new ChannelDef("x-acme-aux1", "bpm", null, 1, Personal: true));
            w.DefineChannel(new ChannelDef(ChannelIds.DriverRrInterval, "s", null, null));
            w.WriteSamples(new SampleBlock("x-acme-aux1", 0, [150, 151], null));
            w.WriteSamples(new SampleBlock(ChannelIds.DriverRrInterval, 400_000_000, [0.8, 0.79], [400_000_000, 1_190_000_000]));
            w.Complete();
        }
        var text = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Contains("\"orf\":\"1.5\"", text);
        ms.Position = 0;
        var doc = RunlogReader.Read(ms);
        Assert.True(doc.Channels["x-acme-aux1"].Def.Personal);
        Assert.False(doc.Channels[ChannelIds.DriverRrInterval].Def.Personal);
        Assert.True(ChannelIds.IsPersonal(doc.Channels[ChannelIds.DriverRrInterval].Def));
    }
}
