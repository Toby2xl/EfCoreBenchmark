using EfCoreBenchmark.Data;
using EfCoreBenchmark.DTOs;
using EfCoreBenchmark.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Queries;

public sealed class Optimization3 : IUserActivityQuery
{
    public string Name => "Opt3: drop unused collections";

    public async Task<List<ActiveUserDto>> ExecuteAsync(
        BloggingContext context,
        CancellationToken cancellationToken = default)
    {
        var cutoff = UserActivityComposer.RecentCutoffUtc();

        var comments = await context.Comments
            .TagWith("Opt3: load only the comment, its author and its post")
            .Where(c => c.CreatedAt >= cutoff && c.Post.Category.Name == Category.DotNet)
            .Include(c => c.User)
            .Include(c => c.Post)
            .ToListAsync(cancellationToken);

        var recentDotNetPostIds = context.Comments
            .Where(c => c.CreatedAt >= cutoff && c.Post.Category.Name == Category.DotNet)
            .Select(c => c.PostId);

        var likeCounts = await context.Likes
            .Where(l => recentDotNetPostIds.Contains(l.PostId))
            .GroupBy(l => l.PostId)
            .Select(g => new { PostId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PostId, x => x.Count, cancellationToken);

        var facts = comments.Select(c => new CommentFact(
            c.UserId,
            c.User.Username,
            c.Id,
            c.Text,
            c.CreatedAt,
            c.PostId,
            c.Post.Title,
            likeCounts.GetValueOrDefault(c.PostId)));

        return UserActivityComposer.Compose(facts);
    }
}
