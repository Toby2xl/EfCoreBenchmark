using EfCoreBenchmark.Data;
using EfCoreBenchmark.DTOs;
using EfCoreBenchmark.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Queries;

public sealed class Optimization5 : IUserActivityQuery
{
    public string Name => "Opt5: single query";

    public async Task<List<ActiveUserDto>> ExecuteAsync(
        BloggingContext context,
        CancellationToken cancellationToken = default)
    {
        var cutoff = UserActivityComposer.RecentCutoffUtc();
        var topUserIds = await CandidateUsers.RankAsync(context, cutoff, cancellationToken);

        var users = await context.Users
            .TagWith("Opt5: hydrate the graph with a single SQL statement")
            .AsNoTracking()
            .Where(u => topUserIds.Contains(u.Id))
            .Include(u => u.Comments
                .Where(c => c.CreatedAt >= cutoff && c.Post.Category.Name == Category.DotNet))
                .ThenInclude(c => c.Post)
                .ThenInclude(p => p.Likes)
            .AsSingleQuery()
            .ToListAsync(cancellationToken);

        var facts = users.SelectMany(u => u.Comments.Select(c => new CommentFact(
            u.Id,
            u.Username,
            c.Id,
            c.Text,
            c.CreatedAt,
            c.PostId,
            c.Post.Title,
            c.Post.Likes.Count)));

        return UserActivityComposer.Compose(facts);
    }
}
