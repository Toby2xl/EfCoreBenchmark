using EfCoreBenchmark.Data;
using EfCoreBenchmark.DTOs;
using EfCoreBenchmark.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Queries;

public sealed class Optimization6 : IUserActivityQuery
{
    public string Name => "Opt6: split query";

    public async Task<List<ActiveUserDto>> ExecuteAsync(
        BloggingContext context,
        CancellationToken cancellationToken = default)
    {
        var cutoff = UserActivityComposer.RecentCutoffUtc();
        var topUserIds = await CandidateUsers.RankAsync(context, cutoff, cancellationToken);

        var users = await context.Users
            .TagWith("Opt6: hydrate the graph with one SQL statement per collection")
            .AsNoTracking()
            .Where(u => topUserIds.Contains(u.Id))
            .Include(u => u.Comments
                .Where(c => c.CreatedAt >= cutoff && c.Post.Category.Name == Category.DotNet))
                .ThenInclude(c => c.Post)
                .ThenInclude(p => p.Likes)
            .AsSplitQuery()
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
