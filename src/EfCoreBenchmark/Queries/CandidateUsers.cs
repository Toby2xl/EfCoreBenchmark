using EfCoreBenchmark.Data;
using EfCoreBenchmark.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Queries;

internal static class CandidateUsers
{
    public static Task<List<int>> RankAsync(
        BloggingContext context,
        DateTime cutoff,
        CancellationToken cancellationToken) =>
        context.Comments
            .TagWith("CandidateUsers: rank top commenters on .NET posts")
            .Where(c => c.CreatedAt >= cutoff && c.Post.Category.Name == Category.DotNet)
            .GroupBy(c => c.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.UserId)
            .Take(UserActivityComposer.TopUserCount)
            .Select(x => x.UserId)
            .ToListAsync(cancellationToken);
}
