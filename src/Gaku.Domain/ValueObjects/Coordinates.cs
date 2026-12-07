namespace Gaku.Domain.ValueObjects;

/// <summary>A point on the Earth in WGS-84 decimal degrees.</summary>
public sealed record Coordinates
{
    /// <summary>Latitude in WGS-84 decimal degrees, from -90 (south) to 90 (north).</summary>
    public double Latitude { get; init; }

    /// <summary>Longitude in WGS-84 decimal degrees, from -180 (west) to 180 (east).</summary>
    public double Longitude { get; init; }

    /// <summary>Creates a point from WGS-84 decimal degrees.</summary>
    /// <param name="latitude">Latitude, from -90 to 90.</param>
    /// <param name="longitude">Longitude, from -180 to 180.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="latitude"/> or <paramref name="longitude"/> is outside its range.
    /// </exception>
    public Coordinates(double latitude, double longitude)
    {
        if (latitude is < -90 or > 90)
            throw new ArgumentOutOfRangeException(nameof(latitude), "Latitude must be between -90 and 90.");
        if (longitude is < -180 or > 180)
            throw new ArgumentOutOfRangeException(nameof(longitude), "Longitude must be between -180 and 180.");

        Latitude = latitude;
        Longitude = longitude;
    }

    /// <summary>Calculates the great-circle distance to <paramref name="other"/> in kilometres with the haversine formula.</summary>
    /// <remarks>Treats the Earth as a sphere with a radius of 6,371 km, which is accurate to about 0.5 %.</remarks>
    public double DistanceToKm(Coordinates other)
    {
        const double EarthRadiusKm = 6371.0;
        double dLat = ToRadians(other.Latitude - Latitude);
        double dLon = ToRadians(other.Longitude - Longitude);
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                 + Math.Cos(ToRadians(Latitude)) * Math.Cos(ToRadians(other.Latitude))
                 * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return EarthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;

    /// <summary>Formats the point as <c>(latitude, longitude)</c> with six decimal places.</summary>
    public override string ToString() => $"({Latitude:F6}, {Longitude:F6})";
}
