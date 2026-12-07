namespace Gaku.Domain.Enums;

/// <summary>How physically and technically demanding a trail is.</summary>
/// <remarks>Persisted as its integer value, so members keep their numbers.</remarks>
public enum DifficultyLevel
{
    /// <summary>Short or gentle walk on good paths, suitable for beginners.</summary>
    Easy = 1,

    /// <summary>Longer walk or noticeable climbs that need basic fitness.</summary>
    Moderate = 2,

    /// <summary>Long days, steep climbs or rough terrain that need good fitness and sure footing.</summary>
    Hard = 3,

    /// <summary>Alpine or exposed terrain that may need scrambling, a head for heights or equipment.</summary>
    Expert = 4
}
