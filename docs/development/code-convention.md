# Code convention

Rules for C# and JavaScript code.
When this document and the code disagree, the document wins and the code gets fixed.

## 1. Naming

### 1.1 Project-wide

- **Entities, DTOs, value objects**: singular — `Trail`, `TrailDto`, `Coordinates`
- **C# folders**: plural — `Entities/`, `ValueObjects/`
- **Interfaces**: `I` prefix + singular noun — `ITrailRepository`, `IUnitOfWork`
- **DB tables**: singular — `Trail`, `Waypoint`. Set the name explicitly with `builder.ToTable("Trail")` in
  the entity's `IEntityTypeConfiguration`.
- **Enums**: singular type name, plural only for `[Flags]` — `DifficultyLevel`, `TrailType`
- **OpenStreetMap**: written as `OSM`

### 1.2 C# casing

| Element | Case | Example |
| --- | --- | --- |
| Type, method, property, event, enum member | PascalCase | `TrailService`, `GetNearbyAsync`, `DistanceKm` |
| Constant (any visibility) | PascalCase | `TileUrl` |
| Private static readonly field | PascalCase | `JsonOptions` |
| Private instance field | `_camelCase` | `_waypoints` |
| Parameter, local variable | camelCase | `radiusKm`, `cancellationToken` |
| Async method | `Async` suffix | `CreateAsync` |
| Test method | `Method_Scenario_Expected` | `GetByIdAsync_MissingId_ReturnsNull` |

Units go in the name when the type doesn't carry them: `DistanceKm`, `ElevationGainMeters`.

### 1.3 JavaScript casing

| Element | Case | Example |
| --- | --- | --- |
| Function, variable, parameter | camelCase | `renderTrails`, `elementId` |
| Module-level constant holding a fixed value | camelCase, or UPPER_SNAKE_CASE for a true constant | `maps`, `MAX_ZOOM` |
| Class | PascalCase | `TrailLayer` |
| File | kebab-case | `leaflet-interop.js` |

Functions exported to Blazor through `IJSRuntime` keep the same name on both sides: `initMap` in JS is invoked as
`"initMap"` from `LeafletInterop`.

## 2. C#

### 2.1 Style

- File-scoped namespaces matching the folder path.
- Primary constructors for dependency injection.
- `record` for DTOs and request types; `class` for entities with behaviour.
- Nullable reference types are on (`Directory.Build.props`). Mark optional values with `?` rather than suppressing
  warnings with `!`.
- Return `IReadOnlyList<T>` from services and repositories.
- Every async public method takes `CancellationToken cancellationToken = default` as its last parameter and passes it
  on.
- `var` when the type is obvious from the right-hand side; the explicit type otherwise.
- Never `async void`, except Blazor event handlers that the framework requires.

### 2.2 XML documentation comments

Document every public type and member in `Gaku.Domain` and `Gaku.Application`, and every interface in any layer.
Implementations of a documented interface inherit its docs with `/// <inheritdoc/>` instead of repeating them.
Private members get a comment only when the reason behind the code isn't visible from the code.

| Tag | Use |
| --- | --- |
| `<summary>` | One or two sentences on what the member does. Always present. |
| `<param name="x">` | When the name and type don't say everything: units, ranges, what `null` means. |
| `<returns>` | When the return value needs explaining, e.g. what an empty list or `null` means. Skip for `Task` with no result. |
| `<exception cref="T">` | Every exception the caller is expected to handle. |
| `<remarks>` | Background, rate limits, performance notes. |
| `<paramref>`, `<see cref>`, `<c>` | References to parameters, other members, and inline code. |

```csharp
/// <summary>
/// Fetches hiking paths within <paramref name="bounds"/> from the Overpass API
/// (<c>highway=path/track</c> with <c>sac_scale</c> or <c>route=hiking</c>).
/// </summary>
/// <param name="bounds">The map area to search, in WGS-84 decimal degrees.</param>
/// <param name="cancellationToken">A token to cancel the request.</param>
/// <returns>
/// One OSM trail per matching way whose path has at least two points,
/// or an empty list if the Overpass request fails.
/// </returns>
Task<IReadOnlyList<OsmTrailData>> GetTrailsInBoundsAsync(BoundingBox bounds, CancellationToken cancellationToken = default);
```

A one-sentence summary fits on one line: `/// <summary>Map display metadata.</summary>`.

## 3. JavaScript

### 3.1 Style

- ES modules: `import` and `export`, no globals. Blazor loads each file with `import()` through `IJSRuntime`.
- `const` by default, `let` when the binding is reassigned, never `var`.
- Four-space indentation, single quotes, semicolons.
- `===` and `!==`, never `==` and `!=`.
- Optional chaining (`?.`) and nullish coalescing (`??`) instead of manual `null` checks.
- Functions that only the module uses stay unexported.

### 3.2 JSDoc comments

JSDoc is the JavaScript counterpart of XML documentation comments: same structure, different syntax. The type goes
in braces, because JavaScript has no type in the signature.

Document every exported function. Unexported helpers get a one-line summary when the name isn't enough.

| C# XML doc | JSDoc |
| --- | --- |
| `<summary>` | First paragraph of the `/** */` block, no tag |
| `<param name="x">` | `@param {type} x - description` |
| optional parameter | `@param {number} [zoom=13] - description` |
| object parameter property | `@param {number} trail.difficulty - description` |
| `<returns>` | `@returns {type} description`, left out for functions that return nothing |
| `<exception cref="T">` | `@throws {Error} description` |
| `<remarks>` | Further paragraphs after the summary |
| `<see cref="X"/>` | `{@link X}` |

```js
/**
 * Creates a Leaflet map in the given element and registers it under the element ID.
 * A map already registered under the same ID is removed first.
 *
 * @param {string} elementId - ID of the container element.
 * @param {number} lat - Centre latitude, WGS-84.
 * @param {number} lon - Centre longitude, WGS-84.
 * @param {number} zoom - Initial zoom level, 0–19.
 */
export function initMap(elementId, lat, lon, zoom) { … }
```

An object shape used by several functions gets a `@typedef`, the counterpart of a DTO:

```js
/**
 * @typedef {Object} TrailData
 * @property {string} name
 * @property {string} difficulty - `easy`, `moderate`, `hard` or `expert`.
 * @property {{latitude: number, longitude: number}[]} path
 */
```

## 4. Comments in code

Comments inside a method body explain why the code is written the way it is: a constraint, a workaround, a decision
that a reader would otherwise undo. They don't narrate what the next line does.

A `TODO` carries enough context to act on without the author: `// TODO: retry on HTTP 429 from Overpass`.
