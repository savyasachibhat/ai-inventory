# Inventory API

A product catalog API built with ASP.NET Core 10 and SQL Server. Originally project 2 of the [backend portfolio](../../ROADMAP.md) — this copy is **Milestone 6 of the [AI portfolio](../../ROADMAP.md)** ("AI features in a real app"), reused rather than rebuilt so the AI features below have a real, already-working domain to attach to instead of a toy one built just for the occasion.

## AI portfolio additions (Milestone 6)

**Status: done and fully verified live — all three features confirmed against the real Anthropic API and the real SQL Server LocalDB-backed domain, not just compiled.**

| Endpoint | What it does |
|---|---|
| `POST /api/v1/ai/search-natural` | A free-text query (`{ "query": "..." }`) is turned into the same typed filters `GET /api/v1/products` already accepts — category, price range, stock, sort — via Claude's structured-output feature. Returns the matching products plus the interpreted filters, so you can see exactly what Claude understood from the free text. |
| `GET /api/v1/ai/low-stock-report?threshold=10` | Queries every product at or below the threshold, then asks Claude to summarize the list into 2-4 readable sentences, flagging zero-stock items as urgent. Skips the Claude call entirely (and returns a canned message) if nothing is below the threshold — no reason to spend an API call summarizing an empty list. |
| `POST /api/v1/ai/classify` | Given `{ "name": "...", "description": "..." }`, Claude suggests which of the *actual* existing categories the product belongs in — the schema constrains `categoryName` to an enum built from the real category names fetched from the DB at request time, so it can never hallucinate a category that doesn't exist. |

**No Voyage AI / embeddings here, deliberately.** All three features are intent-parsing or classification problems against a small, known set of fields and category names — not semantic-similarity search. Claude's structured output alone is the right tool; there's nothing for an embedding model to add. (Contrast with `01-knowledge-agent`'s Milestone 3/4, where semantic search over a document corpus is exactly what embeddings are for.)

**No Semantic Kernel plugin layer, same reasoning as `01-knowledge-agent`'s Milestone 5**: no official Semantic Kernel Anthropic connector exists on NuGet, so this calls the Anthropic SDK directly.

**A real bug found by testing a deliberately awkward query, and fixed**: asking `search-natural` for *"electronics that are out of stock"* initially returned both the one truly-out-of-stock item **and** a well-stocked one. Root cause: the existing `ProductQueryParameters.InStockOnly` is one-directional by design (`true` = require stock > 0; `false`/`null` = no stock filter at all) — there was no way to express "out of stock only" through it, so Claude correctly left it `false` (meaning "don't filter"), and the query silently returned everything. This wasn't an AI misunderstanding; it was a domain-model gap the AI correctly exposed. Fixed by replacing the boolean with a 3-way `StockFilter` enum (`Any` / `InStockOnly` / `OutOfStockOnly`) in the natural-language layer only — `ProductFilterBuilder` (the extracted, V1-matching filter helper) still only knows `InStockOnly`; the new `OutOfStockOnly` case is applied as one extra `Where` clause in `NaturalLanguageSearchService` itself, since that's the layer allowed to do more than the plain REST endpoint. Verified live before and after: before the fix, 2 items came back (1 out of stock, 1 with 150 in stock); after, exactly the 1 out-of-stock item. A regression test (`SearchNatural_OutOfStockQuery_ReturnsOnlyZeroStockItems`) guards this.

**An honest finding, not a bug**: classifying a "Steel Lunch Box" against this seed data's only 3 categories (Electronics / Groceries / Stationery) produced `Stationery`, with a visibly strained rationale ("similar to other desk and workplace organizational supplies"). This is correct behavior given the constraint, not a model failure — the schema forces a pick from a real but genuinely too-small category list, and a lunch box doesn't cleanly fit any of the three. A clearer case ("Bluetooth Earphones" → `Electronics`, confident rationale) confirms classification works well when a real fit exists; the lunch box case just shows what happens at the edge of a small seed dataset.

**Shared filter helper, not a refactor of existing code**: `Common/ProductFilterBuilder.cs` extracts the exact same filter-building logic `ProductsController.GetAll` (V1) already has inline, so the natural-language endpoint doesn't become a third copy of it. V1 and V2 controllers were deliberately left untouched — they're existing, tested code outside this milestone's scope, and the small risk of a refactor wasn't worth it for a one-feature addition. The existing V1/V2 duplication (noted but not caused by this change) remains as-is.

**Error handling and rate limiting**: `AnthropicApiException` is now caught by the existing `ExceptionHandlingMiddleware` (the project's established custom-middleware pattern, not `01-knowledge-agent`'s newer `IExceptionHandler` approach — kept consistent with what this project already does) with the same 401→502 / 429→429 / 5xx→503 mapping used across the AI portfolio. All three AI endpoints sit behind a 20-requests/minute rate limiter (`anthropic-calls`), same policy name and threshold as the other AI-portfolio projects.

### Tools & concepts used (Milestone 6)

| Tool / Concept | What it is | Why it's used here |
|---|---|---|
| **Structured output for intent parsing** | Claude's JSON-schema feature, applied to turning a free-text search into typed filter fields | Natural-language search ("electronics under 500 rupees that are in stock") becomes the *exact same* typed query object the existing REST filters already accept — no separate, parallel search implementation |
| **Dynamic enum constraints built from real DB data** | The JSON schema's allowed category names are fetched from the database at request time, not hardcoded | Guarantees Claude can only pick a category that actually exists — structurally impossible to hallucinate a fake one |
| **Deliberately no embeddings/Voyage AI here** | — | All 3 features (search-intent parsing, report summarization, category classification) are small-known-set classification problems, not "find similar meaning across a big corpus" problems — embeddings would have added nothing |
| **Shared filter-building helper** | One function that applies search/category/price/stock filters to a database query | Avoids the new AI search endpoint becoming a *third* copy of filter logic that already existed twice (once per API version) |
| **3-way stock filter** (`Any` / `InStockOnly` / `OutOfStockOnly`) | A fix found by testing: the existing filter could only express "require in stock," never "require out of stock" | A real domain-model gap the AI correctly exposed by testing an awkward query — not an AI mistake, a gap in what the underlying system could even express |
| **`dotnet user-secrets`** | A per-project local secret store outside the source tree | Keeps the real Anthropic key out of `appsettings.json` and out of git entirely, same as every other project in this portfolio |

Everything below this point is the **original backend-portfolio content**, unchanged, and still accurate for the base API.

---

The focus here is REST API design itself — not just CRUD, but the things that separate a basic API from a well-designed one: paging, filtering, validation, versioning, and clear error responses.

## What this project shows

- **Paging, filtering, and sorting together.** `GET /api/v1/products` supports page number, page size (capped at 100 so no one can ask for everything at once), searching by name or SKU, filtering by category/price range/in-stock status, and sorting by name, price, or stock.
- **Validation beyond "is this field empty".** FluentValidation checks field rules (SKU format, price must be positive, stock can't be negative) and also checks the database — for example, creating a product with a category ID that doesn't exist fails validation, not with a confusing database error later.
- **One consistent error shape for everything.** A single piece of middleware catches every error and turns it into the same JSON shape (the standard `ProblemDetails` format): validation errors return the field-by-field problems, a missing product returns 404, a duplicate SKU returns 409, and anything unexpected returns 500 without leaking internal details.
- **Real API versioning.** `v1` and `v2` of `GET /products` return different shapes on purpose — `v2` nests the category as an object and renames `stockQuantity` to `stock` with an extra `inStock` flag. This is the kind of breaking change that actually needs a new version, not just a new field tacked on.
- **Soft delete.** Deleting a product just marks it inactive — it isn't removed from the database. A query filter on the `Product` entity makes it disappear from every normal read automatically, so nobody has to remember to filter it out by hand.
- **Partial updates done properly.** `PUT` replaces every field; `PATCH` only changes the fields you actually send — leaving a field out means "don't touch it", not "clear it".

## Running locally

You need the .NET 10 SDK installed. The connection string in `appsettings.json` points to SQL Server LocalDB — nothing to set up, the app creates the database and tables the first time it runs.

```bash
cd src/InventoryApi.Api
dotnet run
```

Try it at `/swagger` — there's a separate Swagger document for each API version, switchable from the dropdown in the top right.

The database comes pre-loaded with 3 categories and 5 products (one of them, a USB-C Charger, deliberately out of stock, to make the `inStockOnly` filter demo-able right away).

To use the Milestone 6 AI endpoints, set a real Anthropic key via `dotnet user-secrets` (see the AI portfolio root's `SETUP-GUIDE.md`) — never in `appsettings.json`:

```bash
cd src/InventoryApi.Api
dotnet user-secrets set "Anthropic:ApiKey" "sk-ant-..."
```

## API

| Method | Route | What it does |
|---|---|---|
| GET | `/api/v1/products` | List products — supports paging, search, filters, sorting |
| GET | `/api/v1/products/{id}` | Get one product |
| POST | `/api/v1/products` | Create a product |
| PUT | `/api/v1/products/{id}` | Replace a product completely |
| PATCH | `/api/v1/products/{id}` | Change only the fields you send |
| DELETE | `/api/v1/products/{id}` | Soft-delete a product |
| GET | `/api/v2/products` and `/api/v2/products/{id}` | Same products, different (nested) shape |
| GET | `/api/v1/categories` | List categories |
| POST | `/api/v1/categories` | Create a category |

Query parameters for `GET /api/v1/products`: `page`, `pageSize` (max 100), `search`, `categoryId`, `minPrice`, `maxPrice`, `inStockOnly`, `sortBy` (`Name`/`Price`/`Stock`), `sortDescending`.

## Tests

```bash
dotnet test
```

25 tests: a few small unit tests (paging math, the validator's rules), and the rest full integration tests hitting the API over real HTTP — paging, filtering, both success and failure cases for creating a product, soft delete, and a test that checks `v1` and `v2` really do return different shapes for the same product. All of this runs against an in-memory database, so `dotnet test` never needs SQL Server. Milestone 6 adds `AiEndpointsTests` (3 tests) — these do call the real Anthropic API and self-skip (not fail) if no key is configured, same convention as the AI portfolio's other projects.

## EF Core migrations

The `dotnet-ef` tool is installed just for this project (see `dotnet-tools.json`):

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Name> --project src/InventoryApi.Api --startup-project src/InventoryApi.Api --output-dir Data/Migrations
```

## Tools, packages & software

**Software & runtime**

| Item | Version | Why it's used |
|---|---|---|
| .NET SDK / ASP.NET Core | `net10.0` | Builds and runs the versioned REST API |
| SQL Server LocalDB | Local dev | Stores products and categories with soft-delete filtering |
| `dotnet-ef` (local tool) | `10.0.1` | Creates and applies database migrations for this repo only (see `dotnet-tools.json`) |

**Backend packages**

| Package | Version | Why it's used |
|---|---|---|
| `Asp.Versioning.Mvc` | `8.1.0` | Adds real URL-based API versioning (`/api/v1` and `/api/v2`) |
| `Asp.Versioning.Mvc.ApiExplorer` | `8.1.0` | Exposes each API version separately so Swagger can show a dropdown per version |
| `FluentValidation` | `11.11.0` | Defines readable validation rules for create/update requests (including DB checks) |
| `FluentValidation.DependencyInjectionExtensions` | `11.11.0` | Registers validators automatically with ASP.NET Core dependency injection |
| `Microsoft.EntityFrameworkCore.SqlServer` | `10.0.1` | Connects Entity Framework Core to SQL Server |
| `Microsoft.EntityFrameworkCore.Design` | `10.0.1` | Lets `dotnet-ef` generate migrations from our C# models |
| `Swashbuckle.AspNetCore` | `11.0.1` | Serves Swagger UI with separate docs for `v1` and `v2` |
| `System.Security.Cryptography.Pkcs` | `9.0.23` | Explicit version pin for cryptographic support needed by SQL Server libraries |
| `Anthropic` | `13.24.0` | Official .NET SDK for calling Claude — powers Milestone 6's 3 AI endpoints |

**Testing packages**

| Package | Version | Why it's used |
|---|---|---|
| `xunit` | `2.9.3` | Runs unit tests (paging, validators) and integration tests |
| `xunit.runner.visualstudio` | `3.1.4` | Lets `dotnet test` and Visual Studio discover and run xUnit tests |
| `Microsoft.NET.Test.Sdk` | `17.14.1` | Core test runner platform used by `dotnet test` |
| `Microsoft.AspNetCore.Mvc.Testing` | `10.0.1` | Boots the real API in memory to test HTTP routes, `v1`/`v2` shapes, and errors |
| `Microsoft.EntityFrameworkCore.InMemory` | `10.0.1` | Replaces SQL Server during tests so `dotnet test` needs no real database |
| `coverlet.collector` | `6.0.4` | Collects code coverage data when running tests |

## Folder structure

```
backend/
  InventoryApi.slnx
  dotnet-tools.json
  src/InventoryApi.Api/
    Common/              # paging, query parameters, custom exceptions, Swagger version setup
    Controllers/
      V1/
      V2/
    Data/                 # DbContext, seeder, migrations
    Middleware/           # the one place that turns errors into ProblemDetails
    Models/
      Entities/
      Dtos/
        V1/
        V2/
    Validators/           # FluentValidation rules
  tests/InventoryApi.Tests/
    Unit/
    Integration/
```

## Next steps (not yet done)

Docker, automatic testing on every push (CI/CD), and putting this online with a live link — still to do for every project in the portfolio, see [ROADMAP.md](../../ROADMAP.md).
