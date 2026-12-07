using Gaku.Domain.ValueObjects;

namespace Gaku.Domain.Entities;

/// <summary>A named hiking area, such as a valley or mountain range, around a centre point.</summary>
public class Location
{
    /// <summary>Unique identifier, assigned on creation.</summary>
    public Guid Id { get; private set; }

    /// <summary>Display name of the area.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Country the area lies in.</summary>
    public string Country { get; private set; } = string.Empty;

    /// <summary>Region within the country, or <c>null</c> if unknown.</summary>
    public string? Region { get; private set; }

    /// <summary>Centre point of the area.</summary>
    public Coordinates Center { get; private set; } = default!;

    /// <summary>
    /// ID of the OpenStreetMap element the location was taken from, unique only together with <see cref="OsmType"/>;
    /// <c>null</c> if the location doesn't come from OpenStreetMap.
    /// </summary>
    public long? OsmId { get; private set; }

    /// <summary>
    /// Type of the OpenStreetMap element: <c>node</c>, <c>way</c> or <c>relation</c>;
    /// <c>null</c> if the location doesn't come from OpenStreetMap.
    /// </summary>
    public string? OsmType { get; private set; }

    private Location() { }

    /// <summary>Creates a location with a new <see cref="Id"/>.</summary>
    /// <param name="region">Region within the country, or <c>null</c> if unknown.</param>
    /// <param name="osmId">ID of the OpenStreetMap element, or <c>null</c> if the location doesn't come from OpenStreetMap.</param>
    /// <param name="osmType">Type of the OpenStreetMap element (<c>node</c>, <c>way</c> or <c>relation</c>), or <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="name"/>, <paramref name="country"/> or <paramref name="center"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> or <paramref name="country"/> is empty or whitespace.</exception>
    public static Location Create(
        string name,
        string country,
        Coordinates center,
        string? region = null,
        long? osmId = null,
        string? osmType = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(country);
        ArgumentNullException.ThrowIfNull(center);

        return new Location
        {
            Id = Guid.NewGuid(),
            Name = name,
            Country = country,
            Center = center,
            Region = region,
            OsmId = osmId,
            OsmType = osmType
        };
    }
}
