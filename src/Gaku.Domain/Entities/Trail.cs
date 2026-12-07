using Gaku.Domain.Enums;
using Gaku.Domain.ValueObjects;

namespace Gaku.Domain.Entities;

/// <summary>A hiking trail with its route, difficulty, tags and waypoints.</summary>
public class Trail
{
    /// <summary>Unique identifier, assigned on creation.</summary>
    public Guid Id { get; private set; }

    /// <summary>Display name of the trail.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Free-text description; may be empty.</summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>How demanding the trail is.</summary>
    public DifficultyLevel Difficulty { get; private set; }

    /// <summary>Length of the trail in kilometres; always greater than zero.</summary>
    public double DistanceKm { get; private set; }

    /// <summary>Total ascent along the trail in metres.</summary>
    public int ElevationGainMeters { get; private set; }

    /// <summary>Where the trail starts.</summary>
    public Coordinates StartPoint { get; private set; } = default!;

    /// <summary>Where the trail ends.</summary>
    public Coordinates EndPoint { get; private set; } = default!;

    /// <summary>Country the trail lies in.</summary>
    public string Country { get; private set; } = string.Empty;

    /// <summary>Region within the country.</summary>
    public string Region { get; private set; } = string.Empty;

    /// <summary>Whether the trail is a loop or one-way.</summary>
    public TrailType Type { get; private set; }

    /// <summary>When the trail was created, in UTC.</summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>When <see cref="Update"/> last changed the trail, in UTC; <c>null</c> if it never has.</summary>
    public DateTime? UpdatedAt { get; private set; }

    /// <summary>
    /// Lowercase, trimmed tags without duplicates. Add tags with <see cref="AddTag"/>, which normalises them.
    /// </summary>
    public List<string> Tags { get; private set; } = [];

    // EF Core finds this field by its name as the backing field of Waypoints and adds loaded waypoints to it directly.
    private readonly List<Waypoint> _waypoints = [];

    /// <summary>Waypoints along the trail, not necessarily sorted by <see cref="Waypoint.Order"/>.</summary>
    public IReadOnlyList<Waypoint> Waypoints => _waypoints.AsReadOnly();

    private Trail() { }

    /// <summary>Creates a trail with a new <see cref="Id"/> and <see cref="CreatedAt"/> set to now.</summary>
    /// <param name="distanceKm">Length in kilometres; must be greater than zero.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="name"/>, <paramref name="country"/>, <paramref name="startPoint"/> or <paramref name="endPoint"/>
    /// is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> or <paramref name="country"/> is empty or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="distanceKm"/> is zero or negative.</exception>
    public static Trail Create(
        string name,
        string description,
        DifficultyLevel difficulty,
        double distanceKm,
        int elevationGainMeters,
        Coordinates startPoint,
        Coordinates endPoint,
        string country,
        string region,
        TrailType type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(country);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(distanceKm);
        ArgumentNullException.ThrowIfNull(startPoint);
        ArgumentNullException.ThrowIfNull(endPoint);

        return new Trail
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = description,
            Difficulty = difficulty,
            DistanceKm = distanceKm,
            ElevationGainMeters = elevationGainMeters,
            StartPoint = startPoint,
            EndPoint = endPoint,
            Country = country,
            Region = region,
            Type = type,
            CreatedAt = DateTime.UtcNow
        };
    }

    /// <summary>Adds <paramref name="waypoint"/> to <see cref="Waypoints"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="waypoint"/> is <c>null</c>.</exception>
    public void AddWaypoint(Waypoint waypoint)
    {
        ArgumentNullException.ThrowIfNull(waypoint);
        _waypoints.Add(waypoint);
    }

    /// <summary>
    /// Adds <paramref name="tag"/> to <see cref="Tags"/> in lowercase and trimmed.
    /// A tag already present, compared case-insensitively, is ignored.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="tag"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="tag"/> is empty or whitespace.</exception>
    public void AddTag(string tag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        string normalised = tag.ToLowerInvariant().Trim();
        if (!Tags.Contains(normalised, StringComparer.OrdinalIgnoreCase))
            Tags.Add(normalised);
    }

    /// <summary>Replaces the editable details of the trail and sets <see cref="UpdatedAt"/> to now.</summary>
    /// <param name="distanceKm">Length in kilometres; must be greater than zero.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="distanceKm"/> is zero or negative.</exception>
    public void Update(
        string name,
        string description,
        DifficultyLevel difficulty,
        double distanceKm,
        int elevationGainMeters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(distanceKm);

        Name = name;
        Description = description;
        Difficulty = difficulty;
        DistanceKm = distanceKm;
        ElevationGainMeters = elevationGainMeters;
        UpdatedAt = DateTime.UtcNow;
    }
}
