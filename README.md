# Inventory API

A product catalog API built with ASP.NET Core 10 and SQL Server. Originally project 2 of the [backend portfolio](../../ROADMAP.md) — this copy is **Milestone 6 of the [AI portfolio](../../ROADMAP.md)** ("AI features in a real app"), reused rather than rebuilt so the AI features below have a real, already-working domain to attach to instead of a toy one built just for the occasion.

## AI portfolio additions (Milestone 6)

**Status: reused, not yet modified.** This folder is a copy of `api projects/02-inventory-api/backend` with its git history intact — its original `origin` remote has already been removed (same lesson learned during the cloud portfolio's own reuse: a copied `.git` directory carries over its old remote, and pushing without checking first can land a commit on the wrong repo). A new GitHub repo needs to be created and added as `origin` before this gets pushed anywhere.

No AI features exist here yet — that needs the funded Anthropic + Voyage AI keys from the AI portfolio root's `SETUP-GUIDE.md`. Once those exist, this milestone adds:

| Feature | What it does |
|---|---|
| Natural-language inventory search | A free-text query ("low stock items under the electronics category") gets turned into a real filtered search against the existing `GET /api/v1/products` filters, instead of requiring the caller to already know the exact filter parameter names |
| Low-stock report summarization | Claude summarizes a generated low-stock report into a short, readable paragraph |
| Auto-classification | New item descriptions get an auto-suggested category via Claude, rather than requiring manual category selection on every create |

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

22 tests: a few small unit tests (paging math, the validator's rules), and the rest full integration tests hitting the API over real HTTP — paging, filtering, both success and failure cases for creating a product, soft delete, and a test that checks `v1` and `v2` really do return different shapes for the same product. All of this runs against an in-memory database, so `dotnet test` never needs SQL Server.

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
