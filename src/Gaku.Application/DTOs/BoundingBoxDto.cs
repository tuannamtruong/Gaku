namespace Gaku.Application.DTOs;

/// <summary>Geographic bounding box in WGS-84 decimal degrees.</summary>
public record BoundingBoxDto(
    double MinLatitude,
    double MinLongitude,
    double MaxLatitude,
    double MaxLongitude);
