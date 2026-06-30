using EfCoreBenchmark.Data;
using EfCoreBenchmark.DTOs;
using EfCoreBenchmark.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Queries;

public sealed class Optimization8 : IUserActivityQuery
{
    public string Name => "Opt8: two-phase";

    public async Task<List<ActiveUserDto>> ExecuteAsync(
        BloggingContext context,
        CancellationToken cancellationToken = default)
    {
        var cutoff = UserActivityComposer.RecentCutoffUtc();

        var topUsers = await context.Comments
            .TagWith("Opt8 phase 1: group and rank top users in SQL")
            .Where(c => c.CreatedAt >= cutoff && c.Post.Category.Name == Category.DotNet)
            .GroupBy(c => new { c.UserId, c.User.Username })
            .Select(g => new { g.Key.UserId, g.Key.Username, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.UserId)
            .Take(UserActivityComposer.TopUserCount)
            .ToListAsync(cancellationToken);

        var userIds = topUsers.Select(u => u.UserId).ToList();

        var facts = await context.Comments
            .TagWith("Opt8 phase 2: project the facts for the ranked users")
            .Where(c => c.CreatedAt >= cutoff
                        && c.Post.Category.Name == Category.DotNet
                        && userIds.Contains(c.UserId))
            .Select(c => new
            {
                c.UserId,
                CommentId = c.Id,
                c.Text,
                c.CreatedAt,
                c.PostId,
                c.Post.Title,
                LikeCount = c.Post.Likes.Count
            })
            .ToListAsync(cancellationToken);

        var factsByUser = facts.ToLookup(f => f.UserId);

        return topUsers
            .Select(user =>
            {
                var userFacts = factsByUser[user.UserId];

                var topPosts = userFacts
                    .GroupBy(f => new { f.PostId, f.Title, f.LikeCount })
                    .Select(g => new PostDto(g.Key.PostId, g.Key.Title, g.Key.LikeCount))
                    .OrderByDescending(p => p.LikeCount)
                    .ThenBy(p => p.PostId)
                    .Take(UserActivityComposer.TopPostCount)
                    .ToList();

                var latestComments = userFacts
                    .OrderByDescending(f => f.CreatedAt)
                    .ThenByDescending(f => f.CommentId)
                    .Take(UserActivityComposer.LatestCommentCount)
                    .Select(f => new CommentDto(f.CommentId, f.Text, f.CreatedAt, f.PostId))
                    .ToList();

                return new ActiveUserDto(
                    user.UserId,
                    user.Username,
                    user.Count,
                    topPosts,
                    latestComments);
            })
            .ToList();
    }
}
