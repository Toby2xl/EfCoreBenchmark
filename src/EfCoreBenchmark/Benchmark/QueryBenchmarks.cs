using BenchmarkDotNet.Attributes;
using EfCoreBenchmark.Data;
using EfCoreBenchmark.DTOs;
using EfCoreBenchmark.Queries;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Benchmark;

[Config(typeof(BenchmarkConfig))]
public class QueryBenchmarks
{
    private DbContextFactory _factory = null!;

    [GlobalSetup]
    public async Task GlobalSetup()
    {
        _factory = new DbContextFactory();
        await SeedData.EnsureCreatedAndSeededAsync(_factory, ResolveDatasetSize());

        await using var context = _factory.Create();
        _ = await context.Categories.AsNoTracking().FirstOrDefaultAsync();
    }

    [Benchmark(Baseline = true)]
    public Task<List<ActiveUserDto>> Original() => Execute(new OriginalQuery());

    [Benchmark]
    public Task<List<ActiveUserDto>> Optimization1() => Execute(new Optimization1());

    [Benchmark]
    public Task<List<ActiveUserDto>> Optimization2() => Execute(new Optimization2());

    [Benchmark]
    public Task<List<ActiveUserDto>> Optimization3() => Execute(new Optimization3());

    [Benchmark]
    public Task<List<ActiveUserDto>> Optimization4() => Execute(new Optimization4());

    [Benchmark]
    public Task<List<ActiveUserDto>> Optimization5() => Execute(new Optimization5());

    [Benchmark]
    public Task<List<ActiveUserDto>> Optimization6() => Execute(new Optimization6());

    [Benchmark]
    public Task<List<ActiveUserDto>> Optimization7() => Execute(new Optimization7());

    [Benchmark]
    public Task<List<ActiveUserDto>> Optimization8() => Execute(new Optimization8());

    private async Task<List<ActiveUserDto>> Execute(IUserActivityQuery query)
    {
        await using var context = _factory.Create();
        return await query.ExecuteAsync(context);
    }

    private static DatasetSize ResolveDatasetSize()
    {
        var value = Environment.GetEnvironmentVariable("EFCOREBENCH_SIZE");
        return string.Equals(value, "small", StringComparison.OrdinalIgnoreCase)
            ? DatasetSize.Small
            : DatasetSize.Default;
    }
}
