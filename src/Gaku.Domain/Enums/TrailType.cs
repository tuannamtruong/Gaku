namespace Gaku.Domain.Enums;

/// <summary>Shape of a trail's route.</summary>
/// <remarks>Persisted as its integer value, so add new members at the end.</remarks>
public enum TrailType
{
    /// <summary>Ends where it starts.</summary>
    Loop,

    /// <summary>Ends somewhere other than where it starts.</summary>
    OneWay
}
