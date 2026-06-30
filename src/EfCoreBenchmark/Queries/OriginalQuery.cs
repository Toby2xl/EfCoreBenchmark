using EfCoreBenchmark.Data;
using EfCoreBenchmark.DTOs;
using EfCoreBenchmark.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Queries;

public sealed class OriginalQuery : IUserActivityQuery
{
    public string Name => "Original";

    public async Task<List<ActiveUserDto>> ExecuteAsync(
        BloggingContext context,
        CancellationToken cancellationToken = default)
    {
        var cutoff = UserActivityComposer.RecentCutoffUtc();

        var posts = await context.Posts
            .TagWith("Original: load every .NET post with full graph")
            .Where(p => p.Category.Name == Category.DotNet)
            .Include(p => p.Category)
            .Include(p => p.Author)
            .Include(p => p.Likes)
            .Include(p => p.Comments)
                .ThenInclude(c => c.User)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        var facts = new List<CommentFact>();
        foreach (var post in posts)
        {
            var likeCount = post.Likes.Count;
            foreach (var comment in post.Comments)
            {
                if (comment.CreatedAt >= cutoff)
                {
                    facts.Add(new CommentFact(
                        comment.UserId,
                        comment.User.Username,
                        comment.Id,
                        comment.Text,
                        comment.CreatedAt,
                        post.Id,
                        post.Title,
                        likeCount));
                }
            }
        }

        return UserActivityComposer.Compose(facts);
    }
}
