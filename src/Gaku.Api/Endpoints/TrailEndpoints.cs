using Gaku.Application.DTOs;
using Gaku.Application.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Gaku.Api.Endpoints;

public static class TrailEndpoints
{
    public static IEndpointRouteBuilder MapTrailEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/trails").WithTags("Trails");

        group.MapGet("/", GetAllAsync);
        group.MapGet("/{id:guid}", GetByIdAsync);
        group.MapGet("/nearby", GetNearbyAsync);
        group.MapGet("/search", SearchAsync);
        group.MapPost("/", CreateAsync);
        group.MapPut("/{id:guid}", UpdateAsync);
        group.MapDelete("/{id:guid}", DeleteAsync);

        return app;
    }

    private static async Task<Ok<IReadOnlyList<TrailSummaryDto>>> GetAllAsync(
        ITrailService service, CancellationToken cancellationToken)
    {
        IReadOnlyList<TrailSummaryDto> trails = await service.GetAllAsync(cancellationToken);
        return TypedResults.Ok(trails);
    }

    private static async Task<Results<Ok<TrailDto>, NotFound>> GetByIdAsync(
        Guid id, ITrailService service, CancellationToken cancellationToken)
    {
        TrailDto? trail = await service.GetByIdAsync(id, cancellationToken);
        return trail is null ? TypedResults.NotFound() : TypedResults.Ok(trail);
    }

    private static async Task<Ok<IReadOnlyList<TrailSummaryDto>>> GetNearbyAsync(
        double lat, double lon, double radiusKm, ITrailService service, CancellationToken cancellationToken)
    {
        IReadOnlyList<TrailSummaryDto> trails = await service.GetNearbyAsync(lat, lon, radiusKm, cancellationToken);
        return TypedResults.Ok(trails);
    }

    private static async Task<Ok<IReadOnlyList<TrailSummaryDto>>> SearchAsync(
        string q, ITrailService service, CancellationToken cancellationToken)
    {
        IReadOnlyList<TrailSummaryDto> trails = await service.SearchAsync(q, cancellationToken);
        return TypedResults.Ok(trails);
    }

    private static async Task<Created<TrailDto>> CreateAsync(
        CreateTrailRequest request, ITrailService service, CancellationToken cancellationToken)
    {
        TrailDto trail = await service.CreateAsync(request, cancellationToken);
        return TypedResults.Created($"/api/trails/{trail.Id}", trail);
    }

    private static async Task<Results<NoContent, NotFound>> UpdateAsync(
        Guid id, UpdateTrailRequest request, ITrailService service, CancellationToken cancellationToken)
    {
        try
        {
            await service.UpdateAsync(id, request, cancellationToken);
            return TypedResults.NoContent();
        }
        catch (KeyNotFoundException)
        {
            return TypedResults.NotFound();
        }
    }

    private static async Task<NoContent> DeleteAsync(
        Guid id, ITrailService service, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }
}
