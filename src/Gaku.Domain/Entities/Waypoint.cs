using Gaku.Domain.ValueObjects;

namespace Gaku.Domain.Entities;

/// <summary>A named point of interest along a <see cref="Trail"/>, such as a trailhead, hut or summit.</summary>
public class Waypoint
{
    /// <summary>Unique identifier, assigned on creation.</summary>
    public Guid Id { get; private set; }

    /// <summary>Display name of the waypoint.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Position of the waypoint.</summary>
    public Coordinates Location { get; private set; } = default!;

    /// <summary>Altitude above sea level in metres, or <c>null</c> if unknown.</summary>
    public double? ElevationMeters { get; private set; }

    /// <summary>Free-text note, or <c>null</c> if there is none.</summary>
    public string? Description { get; private set; }

    /// <summary>Position along the trail; waypoints with lower values come first.</summary>
    public int Order { get; private set; }

    /// <summary>ID of the <see cref="Trail"/> the waypoint belongs to.</summary>
    public Guid TrailId { get; private set; }

    private Waypoint() { }

    /// <summary>Creates a waypoint with a new <see cref="Id"/>.</summary>
    /// <param name="order">Position along the trail; waypoints with lower values come first.</param>
    /// <param name="elevationMeters">Altitude above sea level in metres, or <c>null</c> if unknown.</param>
    /// <param name="description">Free-text note, or <c>null</c> for none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> or <paramref name="location"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or whitespace.</exception>
    public static Waypoint Create(
        string name,
        Coordinates location,
        int order,
        Guid trailId,
        double? elevationMeters = null,
        string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(location);

        return new Waypoint
        {
            Id = Guid.NewGuid(),
            Name = name,
            Location = location,
            Order = order,
            TrailId = trailId,
            ElevationMeters = elevationMeters,
            Description = description
        };
    }
}
