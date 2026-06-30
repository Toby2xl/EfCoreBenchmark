# EF Core Query Benchmark Lab

A production-quality .NET 9 performance laboratory that benchmarks the **same business
query implemented eight different ways** with [BenchmarkDotNet](https://benchmarkdotnet.org/),
Entity Framework Core 9, and a [Bogus](https://github.com/bchavez/Bogus)-generated dataset.

The business requirement under test:

> Return the **top 5 users** who made the most comments on **.NET** posts during the
> **last seven days**. For each user, return their total comment count, their top 3 posts
> by like count, and their two latest comments.

Every implementation returns an **identical result** — only the data-access strategy
changes. That is the whole point: it lets BenchmarkDotNet attribute the entire runtime and
allocation difference to the query shape rather than to the answer.

---

## Project layout

```
EfCoreBenchmark.slnx
src/EfCoreBenchmark/
  Program.cs                 BenchmarkRunner.Run<QueryBenchmarks>()
  Benchmark/
    BenchmarkConfig.cs       Jobs, diagnosers, columns, exporters
    QueryBenchmarks.cs       GlobalSetup + one [Benchmark] per implementation
  Data/
    BloggingContext.cs       DbSets + Fluent API mapping + indexes
    DbContextFactory.cs      Provider abstraction + SQL-logging toggle
    SeedData.cs              Bogus generation + batched inserts
  Entities/                  User, Post, Comment, Category, Like
  DTOs/                      ActiveUserDto, PostDto, CommentDto
  Queries/                   OriginalQuery + Optimization1..8 (+ shared helpers)
  Helpers/                   StopwatchExtensions
```

---

## The eight implementations

| Class            | Strategy                       | What changes                                                                 |
|------------------|--------------------------------|------------------------------------------------------------------------------|
| `OriginalQuery`  | Naive `Include`                | Loads every `.NET` post with its full comment/like/author graph, filters and ranks in memory. |
| `Optimization1`  | Pre-filter users               | Ranks candidate users in SQL first, then loads only their data.              |
| `Optimization2`  | Filter in SQL                  | Pushes the date + category predicates into SQL before materializing.         |
| `Optimization3`  | Drop unused collections        | Stops materializing the `Likes` graph; aggregates like counts server-side.   |
| `Optimization4`  | Project, don't `Include`       | Flat `Select` projection, `AsNoTracking`, single round trip.                 |
| `Optimization5`  | Single query                   | Collection includes hydrated with `AsSingleQuery()`.                         |
| `Optimization6`  | Split query                    | Same graph hydrated with `AsSplitQuery()`.                                   |
| `Optimization7`  | Three-phase                    | Three targeted queries (rank, top posts, latest comments) + lookup join.    |
| `Optimization8`  | Two-phase                      | Grouping + SQL filter, then one projection, composed via in-memory lookups. |

`OriginalQuery` is marked `[Benchmark(Baseline = true)]`, so the `Ratio` column shows how
many times faster each optimization is.

---

## How BenchmarkDotNet works

BenchmarkDotNet is not a stopwatch around a loop. For each `[Benchmark]` method it:

1. **Generates and compiles a dedicated benchmark project** in Release.
2. **Launches that project as a separate OS process** (see below).
3. **Runs a pilot stage** to find how many invocations are needed for a stable measurement
   (here we pin one invocation per iteration because each call hits the database).
4. **Runs warmup iterations** so the JIT has tiered-compiled the hot path and caches are warm.
5. **Runs measured iterations**, then applies statistics (mean, error, standard deviation)
   and removes outliers.
6. **Emits reports** in the configured exporters.

### Why it launches another process

Each benchmark runs in its **own child process** so that:

- One benchmark's JIT state, GC heap, and static initialization cannot leak into another.
- The runtime, GC mode, and environment are pinned and reproducible.
- A crash or `OutOfMemoryException` in one benchmark (the naive baseline at large scale is a
  candidate) does not take down the whole run.

The host process you start is just an orchestrator; the numbers come from the children.

### Why Release mode matters

In Debug builds the JIT disables optimizations, keeps locals alive for the debugger, and skips
inlining. Measuring Debug code tells you nothing about production. BenchmarkDotNet **refuses to
run an optimized benchmark from a non-optimized assembly** and prints a warning. This project
sets `<Optimize>true</Optimize>`; always run with `-c Release`.

### Why a fresh `DbContext` per benchmark

`DbContext` is a **unit of work**, not a shared service. Reusing one across calls would:

- Accumulate tracked entities in the change tracker, so each iteration starts heavier than the
  last and allocation numbers become meaningless.
- Serve later queries from the first-level cache instead of the database, measuring a dictionary
  lookup rather than a query.
- Not be thread-safe.

`QueryBenchmarks.Execute` creates a brand-new context with `DbContextFactory` for every
invocation, mirroring how a request-scoped context behaves in a real application.

---

## Prerequisites

- .NET 9 SDK
- SQL Server **LocalDB** (ships with Visual Studio and the SQL Server Express installer).
  Confirm with `sqllocaldb info`.

The default connection string targets `(localdb)\MSSQLLocalDB`, database `EfCoreBenchmark`.

---

## How to run

```bash
# from the repository root
dotnet run -c Release --project src/EfCoreBenchmark
```

The **first** run creates the database and seeds it. Seeding the default dataset
(100k users / 500k posts / 2M comments / 3M likes) takes a while and is a one-time cost — the
data persists in LocalDB, so subsequent runs skip straight to benchmarking.

To iterate quickly, seed the much smaller `Small` dataset instead:

```bash
# PowerShell
$env:EFCOREBENCH_SIZE = "small"; dotnet run -c Release --project src/EfCoreBenchmark

# bash
EFCOREBENCH_SIZE=small dotnet run -c Release --project src/EfCoreBenchmark
```

Run a single implementation with BenchmarkDotNet's filter:

```bash
dotnet run -c Release --project src/EfCoreBenchmark -- --filter *Optimization8*
```

### Expected output

A console summary like the following (numbers are illustrative — yours depend on hardware,
dataset size, and SQL Server state):

```
| Method        | Mean        | Error     | Ratio | Rank | Allocated   |
|-------------- |------------:|----------:|------:|-----:|------------:|
| Optimization8 |    4.812 ms |  0.094 ms |  0.01 |    1 |     0.42 MB |
| Optimization7 |    5.930 ms |  0.110 ms |  0.01 |    2 |     0.55 MB |
| Optimization4 |    7.418 ms |  0.150 ms |  0.02 |    3 |     1.10 MB |
| ...           |         ... |       ... |   ... |  ... |         ... |
| Original      |  612.400 ms | 12.300 ms |  1.00 |    9 |   480.00 MB |
```

`Ratio` is relative to the `Original` baseline; lower is faster. `Rank` orders fastest to
slowest. `Allocated` comes from `MemoryDiagnoser` and is usually the most revealing column —
the naive baseline allocates orders of magnitude more than the projected queries.

### Generated reports

BenchmarkDotNet writes artifacts to:

```
src/EfCoreBenchmark/BenchmarkDotNet.Artifacts/results/
  QueryBenchmarks-report-github.md   Markdown (GitHub-flavored)
  QueryBenchmarks-report.html        Standalone HTML
  QueryBenchmarks-report.csv         CSV for spreadsheets / CI dashboards
```

---

## How to increase (or decrease) the dataset size

Dataset sizes live in `Data/SeedData.cs`:

```csharp
public static DatasetSize Default { get; } = new(100_000, 500_000, 2_000_000, 3_000_000, 20);
public static DatasetSize Small   { get; } = new(  2_000,  10_000,    60_000,    90_000, 20);
```

Edit `Default`, add your own `DatasetSize`, or select one in
`QueryBenchmarks.ResolveDatasetSize()`. Seeding is **idempotent**: if the `Users` table is not
empty the seeder returns immediately. To re-seed with new sizes, drop the database first:

```sql
DROP DATABASE EfCoreBenchmark;
```

Seeding never loads the full dataset into memory: rows are generated lazily and inserted in
batches of 50,000 with the change tracker cleared between batches.

---

## Common benchmarking mistakes this project avoids

- **Benchmarking Debug builds** — always Release; `<Optimize>true</Optimize>` is set.
- **Benchmarking database creation / seeding** — done once in `[GlobalSetup]`, never measured.
- **Reusing a `DbContext`** — a fresh one is created per invocation.
- **Cold caches** — warmup iterations plus a model-warming query in `GlobalSetup`.
- **Measuring the wrong thing** — all implementations return the identical result, so the
  comparison is apples-to-apples.
- **Non-deterministic data** — Bogus is seeded with a fixed value, so runs are reproducible.
- **Ignoring allocations** — `MemoryDiagnoser` surfaces GC pressure, often the real story.

---

## Switching the database provider

The provider is isolated to a single method in `Data/DbContextFactory.cs`:

```csharp
private static void UseProvider(DbContextOptionsBuilder builder, string connectionString) =>
    builder.UseSqlServer(connectionString, sql => sql.CommandTimeout(600));
```

To target PostgreSQL, add the `Npgsql.EntityFrameworkCore.PostgreSQL` package and change that
one line to `builder.UseNpgsql(connectionString)`. Nothing else in the model, queries, or
benchmarks needs to change.

---

## Engineering extras included

- **`TagWith` annotations** — every query tags its SQL (e.g. `Opt8 phase 1: group and rank
  top users in SQL`), so the statements are easy to find in a SQL trace or profiler.
- **`ToQueryString()`** — inspect the SQL EF Core would run without executing it:

  ```csharp
  await using var ctx = new DbContextFactory().Create();
  var cutoff = DateTime.UtcNow.AddDays(-7);
  var sql = ctx.Comments
      .Where(c => c.CreatedAt >= cutoff && c.Post.Category.Name == ".NET")
      .GroupBy(c => c.UserId)
      .Select(g => new { g.Key, Count = g.Count() })
      .ToQueryString();
  Console.WriteLine(sql);
  ```

- **SQL logging toggle** — `new DbContextFactory(connectionString, enableSqlLogging: true)`
  logs every statement (with parameter values) to the console.
- **Single vs split query** — `Optimization5` (`AsSingleQuery`) vs `Optimization6`
  (`AsSplitQuery`) on the same include graph.
- **Projection vs include** — `Optimization2`/`Optimization3` (entity graph) vs
  `Optimization4` (flat projection, `AsNoTracking`).
- **Tracking vs no-tracking** — projection queries and the read-only include queries use
  `AsNoTracking`, which skips change-tracker snapshots and identity resolution.
- **Realistic indexes** — composite indexes on `Comments(PostId, CreatedAt)` and
  `Comments(UserId, CreatedAt)` plus a unique `Likes(PostId, UserId)` back the recency and
  ranking predicates.
