namespace OpenRunFormat;

/// <summary>Driver channel ids of the vocabulary (specification 1.5) and the personal-data rule of channels.</summary>
public static class ChannelIds
{
    /// <summary>Prefix of the driver channels: every channel whose id starts with it is personal health data.</summary>
    public const string DriverPrefix = "driver_";

    /// <summary>Heart rate of the driver, in bpm.</summary>
    public const string DriverHeartRate = "driver_heart_rate";

    /// <summary>Interval between two heartbeats, in s: an explicit channel with one sample per beat.</summary>
    public const string DriverRrInterval = "driver_rr_interval";

    /// <summary>Core body temperature of the driver, in °C.</summary>
    public const string DriverCoreTemp = "driver_core_temp";

    /// <summary>Skin temperature of the driver, in °C.</summary>
    public const string DriverSkinTemp = "driver_skin_temp";

    /// <summary>Blood oxygen saturation of the driver, in %.</summary>
    public const string DriverSpo2 = "driver_spo2";

    /// <summary>Breathing rate of the driver, in 1/min.</summary>
    public const string DriverRespirationRate = "driver_respiration_rate";

    /// <summary>True when the id starts with <see cref="DriverPrefix"/> (case-sensitive), so the channel is personal
    /// data whatever its declaration says.</summary>
    public static bool IsPersonal(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return id.StartsWith(DriverPrefix, StringComparison.Ordinal);
    }

    /// <summary>True when the channel is personal data: a <c>driver_</c> id or <see cref="ChannelDef.Personal"/>.</summary>
    public static bool IsPersonal(ChannelDef def)
    {
        ArgumentNullException.ThrowIfNull(def);
        return def.Personal || IsPersonal(def.Id);
    }
}
