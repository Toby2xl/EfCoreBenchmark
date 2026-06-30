using EfCoreBenchmark.Data;
using EfCoreBenchmark.DTOs;

namespace EfCoreBenchmark.Queries;

public interface IUserActivityQuery
{
    string Name { get; }

    Task<List<ActiveUserDto>> ExecuteAsync(BloggingContext context, CancellationToken cancellationToken = default);
}
