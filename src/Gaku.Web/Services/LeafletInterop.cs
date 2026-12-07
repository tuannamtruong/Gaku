using Gaku.Application.DTOs;
using Microsoft.JSInterop;

namespace Gaku.Web.Services;

public sealed class LeafletInterop(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    private async Task<IJSObjectReference> GetModuleAsync(CancellationToken cancellationToken) =>
        _module ??= await js.InvokeAsync<IJSObjectReference>(
            "import", cancellationToken, "./js/leaflet-interop.js");

    public async Task InitMapAsync(
        string elementId, double lat, double lon, int zoom, CancellationToken cancellationToken = default)
    {
        IJSObjectReference module = await GetModuleAsync(cancellationToken);
        await module.InvokeVoidAsync("initMap", cancellationToken, elementId, lat, lon, zoom);
    }

    public async Task RenderTrailsAsync(
        string elementId, IReadOnlyList<OsmTrailDataDto> trails, CancellationToken cancellationToken = default)
    {
        IJSObjectReference module = await GetModuleAsync(cancellationToken);
        await module.InvokeVoidAsync("renderTrails", cancellationToken, elementId, trails);
    }

    public async Task SetViewAsync(
        string elementId, double lat, double lon, int zoom, CancellationToken cancellationToken = default)
    {
        IJSObjectReference module = await GetModuleAsync(cancellationToken);
        await module.InvokeVoidAsync("setView", cancellationToken, elementId, lat, lon, zoom);
    }

    public async Task DestroyMapAsync(string elementId, CancellationToken cancellationToken = default)
    {
        if (_module is null) return;
        await _module.InvokeVoidAsync("destroyMap", cancellationToken, elementId);
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
            await _module.DisposeAsync();
    }
}
