using Gaku.Application.DTOs;
using Gaku.Application.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Gaku.Api.Endpoints;

public static class MapEndpoints
{
    public static IEndpointRouteBuilder MapMapEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/map").WithTags("Map");

        group.MapGet("/info", GetMapInfoAsync);
        group.MapGet("/locations/search", SearchLocationsAsync);

        return app;
    }

    private static async Task<Ok<MapInfoDto>> GetMapInfoAsync(
        double lat, double lon, int zoom, IMapService service, CancellationToken cancellationToken)
    {
        MapInfoDto info = await service.GetMapInfoAsync(lat, lon, zoom, cancellationToken);
        return TypedResults.Ok(info);
    }

    private static async Task<Ok<IReadOnlyList<LocationDto>>> SearchLocationsAsync(
        string q, IMapService service, CancellationToken cancellationToken)
    {
        IReadOnlyList<LocationDto> results = await service.SearchLocationsAsync(q, cancellationToken);
        return TypedResults.Ok(results);
    }
}
