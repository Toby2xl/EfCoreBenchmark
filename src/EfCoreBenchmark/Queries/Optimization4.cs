using EfCoreBenchmark.Data;
using EfCoreBenchmark.DTOs;
using EfCoreBenchmark.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Queries;

public sealed class Optimization4 : IUserActivityQuery
{
    public string Name => "Opt4: project, don't include";

    public async Task<List<ActiveUserDto>> ExecuteAsync(
        BloggingContext context,
        CancellationToken cancellationToken = default)
    {
        var cutoff = UserActivityComposer.RecentCutoffUtc();

        var facts = await context.Comments
            .TagWith("Opt4: flat projection instead of entity graph")
            .AsNoTracking()
            .Where(c => c.CreatedAt >= cutoff && c.Post.Category.Name == Category.DotNet)
            .Select(c => new CommentFact(
                c.UserId,
                c.User.Username,
                c.Id,
                c.Text,
                c.CreatedAt,
                c.PostId,
                c.Post.Title,
                c.Post.Likes.Count))
            .ToListAsync(cancellationToken);

        return UserActivityComposer.Compose(facts);
    }
}
