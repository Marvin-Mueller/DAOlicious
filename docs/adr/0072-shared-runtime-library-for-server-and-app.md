# 0072. A pure runtime library shared by the server and the native app

- Status: proposed
- Date: 2026-12-09
- Extends: [ADR 0037](0037-native-app-with-dotnet-maui.md) (points 3 and 4, "Consequences")

Design and stages: [docs/plans/native-app.md](../plans/native-app.md), section 18c.

## Context
ADR 0037 lets the native app reference `DAOlicious.Domain` only, so it rates on the device
with the same code as the server. Building 18c showed that the domain alone is not enough:
the code that turns the stored flags into a verdict for a party (`RecipeEvaluation`) and the
records the app API sends (`RecipeDetail`, `FlaggedIngredientDto`, `ShoppingLine`,
`PlannedMeal`, the `/api/app/v1` contract) live in `DAOlicious.Data` and `DAOlicious.Web`.
They are pure (no I/O, only `DAOlicious.Domain`), but the app may not reference either
project: `Data` carries SQLite and the server stores, `Web` is ASP.NET Core. Copying them
into the app would give two rating paths and two contracts that drift apart, which the
duplicate-code gate and ADR 0037 point 3 forbid.

## Decision
1. A new project **`src/DAOlicious.Runtime`**: pure C#, references `DAOlicious.Domain` only,
   no packages, no I/O. It holds what the server's runtime path and the app share:
   the read models of a stored recipe and its flags, `RecipeEvaluation` (verdict for a party
   over stored flags), the shopping-list and week-plan records the API sends, and the app
   API contract records (`/api/app/v1`). Namespace `DAOlicious.Runtime`.
2. `DAOlicious.Data` and `DAOlicious.Web` reference it; the move changes no behaviour and no
   JSON (a contract test pins the API's JSON shape before and after).
3. The native app references `DAOlicious.Domain` and `DAOlicious.Runtime`, never `Data` or
   `Web`. An architecture test keeps `Runtime` free of `Data`, `Web`, SQLite and ASP.NET.
4. A second pure project **`src/DAOlicious.App.Core`** holds the app's logic that needs no
   UI: the typed API client, the local SQLite cache, the outbox and the "Today for" party on
   the device. It builds and tests on Linux inside `DAOlicious.slnx`, so the main CI covers
   it without MAUI workloads; the MAUI project `src/DAOlicious.App` stays a thin UI over it.

## Consequences
- One rating path and one contract for server and app; a fix reaches both.
- `Data` shrinks to storage; "what a stored recipe looks like" gets an explicit home.
- Many files change their `using` once (mechanical move, global usings keep it small).
- The architecture test for `Runtime` is a protected path: Marvin adds it, or a manual
  thread does.

## Rejected alternatives
- **Let the app reference `DAOlicious.Data`**: brings SQLite server stores and household
  files onto the device and breaks ADR 0037's boundary.
- **Move the read models into `DAOlicious.Domain`**: the domain is the knowledge-free rule
  core; DTOs of the storage format and an HTTP contract do not belong there.
- **Separate app-side DTOs mapped from the server's**: a second copy of every record and a
  mapping layer that can drift; the contract test would then guard two shapes instead of one.
