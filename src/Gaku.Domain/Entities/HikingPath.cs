using Gaku.Domain.Enums;
using Gaku.Domain.ValueObjects;

namespace Gaku.Domain.Entities;

/// <summary>
/// One OSM way that hikers use: a <c>highway=path</c> or <c>highway=track</c> with a
/// <c>sac_scale</c> tag, a way tagged <c>route=hiking</c>, or a <c>highway=*</c> way of a
/// <c>route=hiking</c> relation.
/// </summary>
/// <remarks>The OSM import job writes these rows, region by region; the application only reads them.</remarks>
public class HikingPath
{
    /// <summary>Name of the OSM extract the path was imported from, for example <c>alps</c>.</summary>
    public string Region { get; private set; } = string.Empty;

    /// <summary>ID of the OSM way; unique within <see cref="Region"/>.</summary>
    public long OsmId { get; private set; }

    /// <summary>The OSM <c>name</c> tag; <c>null</c> if the way has none.</summary>
    public string? Name { get; private set; }

    /// <summary>The OSM <c>surface</c> tag, for example <c>gravel</c>; <c>null</c> if the way has none.</summary>
    public string? Surface { get; private set; }

    /// <summary>
    /// The raw OSM <c>sac_scale</c> value, for example <c>mountain_hiking</c>; <c>null</c> if the way has none.
    /// </summary>
    public string? SacScale { get; private set; }

    /// <summary>The points of the way in order; at least two.</summary>
    public IReadOnlyList<Coordinates> Path { get; private set; } = [];

    /// <summary>The difficulty derived from <see cref="SacScale"/>, or <c>null</c> when it is missing or unknown.</summary>
    public DifficultyLevel? Difficulty => DifficultyFromSacScale(SacScale);

    private HikingPath() { }

    /// <summary>Creates a hiking path from the values of one OSM way.</summary>
    /// <param name="region">Name of the OSM extract the way was imported from, for example <c>alps</c>.</param>
    /// <param name="sacScale">The raw OSM <c>sac_scale</c> value; <c>null</c> if the way has none.</param>
    /// <param name="path">The points of the way in order; at least two.</param>
    /// <exception cref="ArgumentNullException"><paramref name="region"/> or <paramref name="path"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="region"/> is empty or whitespace, or <paramref name="path"/> has fewer than two points.
    /// </exception>
    public static HikingPath Create(
        string region, long osmId, string? name, string? surface, string? sacScale,
        IReadOnlyList<Coordinates> path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(region);
        ArgumentNullException.ThrowIfNull(path);
        if (path.Count < 2)
            throw new ArgumentException("A path needs at least two points.", nameof(path));

        return new HikingPath
        {
            Region = region,
            OsmId = osmId,
            Name = name,
            Surface = surface,
            SacScale = sacScale,
            Path = path
        };
    }

    /// <summary>
    /// Maps the SAC hiking scale (T1 to T6, plus OSM's strolling below T1) onto <see cref="DifficultyLevel"/>.
    /// </summary>
    /// <param name="sacScale">The raw OSM <c>sac_scale</c> value; case and surrounding whitespace are ignored.</param>
    /// <returns>
    /// The difficulty, or <c>null</c> if <paramref name="sacScale"/> is <c>null</c> or not a known grade.
    /// </returns>
    /// <remarks>
    /// strolling (below T1) and T1 hiking → Easy, T2 mountain hiking → Moderate, T3 demanding mountain hiking → Hard,
    /// T4 to T6 (alpine hiking and above) → Expert. See https://wiki.openstreetmap.org/wiki/Key:sac_scale.
    /// </remarks>
    public static DifficultyLevel? DifficultyFromSacScale(string? sacScale) =>
        sacScale?.Trim().ToLowerInvariant() switch
        {
            "strolling" or "hiking" => DifficultyLevel.Easy,
            "mountain_hiking" => DifficultyLevel.Moderate,
            "demanding_mountain_hiking" => DifficultyLevel.Hard,
            "alpine_hiking" or "demanding_alpine_hiking" or "difficult_alpine_hiking" => DifficultyLevel.Expert,
            _ => null
        };
}
