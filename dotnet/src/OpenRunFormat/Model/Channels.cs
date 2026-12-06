namespace OpenRunFormat;

/// <summary>Channel definition. <paramref name="Hz"/> null means explicit timestamps per sample.
/// <paramref name="Personal"/> (spec 1.5) marks the values as personal data; channels whose id starts with
/// <c>driver_</c> are personal even when it is false (see <see cref="ChannelIds.IsPersonal(ChannelDef)"/>).</summary>
public sealed record ChannelDef(string Id, string Unit, string? SourceName, double? Hz, bool Personal = false);

/// <summary>A block of consecutive samples. NaN marks a sample without value.
/// <paramref name="Times"/> is only used by explicit-timestamp channels.</summary>
public sealed record SampleBlock(string Channel, long T0, double[] Values, long[]? Times);

/// <summary>All samples of a channel, blocks merged; timestamps are always explicit (nanoseconds).</summary>
public sealed record ChannelData(ChannelDef Def, long[] Times, double[] Values);
