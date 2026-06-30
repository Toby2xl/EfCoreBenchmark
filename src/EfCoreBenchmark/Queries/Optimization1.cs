using EfCoreBenchmark.Data;
using EfCoreBenchmark.DTOs;
using EfCoreBenchmark.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Queries;

public sealed class Optimization1 : IUserActivityQuery
{
    public string Name => "Opt1: pre-filter users";

    public async Task<List<ActiveUserDto>> ExecuteAsync(
        BloggingContext context,
        CancellationToken cancellationToken = default)
    {
        var cutoff = UserActivityComposer.RecentCutoffUtc();
        var topUserIds = await CandidateUsers.RankAsync(context, cutoff, cancellationToken);

        var comments = await context.Comments
            .Where(c => c.CreatedAt >= cutoff
                        && c.Post.Category.Name == Category.DotNet
                        && topUserIds.Contains(c.UserId))
            .Include(c => c.User)
            .Include(c => c.Post)
                .ThenInclude(p => p.Likes)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var facts = comments.Select(c => new CommentFact(
            c.UserId,
            c.User.Username,
            c.Id,
            c.Text,
            c.CreatedAt,
            c.PostId,
            c.Post.Title,
            c.Post.Likes.Count));

        return UserActivityComposer.Compose(facts);
    }
}
