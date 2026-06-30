using EfCoreBenchmark.Data;
using EfCoreBenchmark.DTOs;
using EfCoreBenchmark.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Queries;

public sealed class Optimization7 : IUserActivityQuery
{
    public string Name => "Opt7: three-phase";

    public async Task<List<ActiveUserDto>> ExecuteAsync(
        BloggingContext context,
        CancellationToken cancellationToken = default)
    {
        var cutoff = UserActivityComposer.RecentCutoffUtc();

        var topUsers = await context.Comments
            .TagWith("Opt7 phase 1: rank users with usernames")
            .Where(c => c.CreatedAt >= cutoff && c.Post.Category.Name == Category.DotNet)
            .GroupBy(c => new { c.UserId, c.User.Username })
            .Select(g => new { g.Key.UserId, g.Key.Username, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.UserId)
            .Take(UserActivityComposer.TopUserCount)
            .ToListAsync(cancellationToken);

        var userIds = topUsers.Select(u => u.UserId).ToList();

        var postRows = await context.Comments
            .TagWith("Opt7 phase 2: distinct posts with like counts")
            .Where(c => c.CreatedAt >= cutoff
                        && c.Post.Category.Name == Category.DotNet
                        && userIds.Contains(c.UserId))
            .Select(c => new { c.UserId, c.PostId, c.Post.Title, LikeCount = c.Post.Likes.Count })
            .Distinct()
            .ToListAsync(cancellationToken);

        var topPostsByUser = postRows
            .GroupBy(r => r.UserId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<PostDto>)g
                    .OrderByDescending(r => r.LikeCount)
                    .ThenBy(r => r.PostId)
                    .Take(UserActivityComposer.TopPostCount)
                    .Select(r => new PostDto(r.PostId, r.Title, r.LikeCount))
                    .ToList());

        var latestRows = await context.Users
            .TagWith("Opt7 phase 3: latest comments per user")
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new
            {
                UserId = u.Id,
                Comments = u.Comments
                    .Where(c => c.CreatedAt >= cutoff && c.Post.Category.Name == Category.DotNet)
                    .OrderByDescending(c => c.CreatedAt)
                    .ThenByDescending(c => c.Id)
                    .Take(UserActivityComposer.LatestCommentCount)
                    .Select(c => new CommentDto(c.Id, c.Text, c.CreatedAt, c.PostId))
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var latestByUser = latestRows.ToDictionary(
            x => x.UserId,
            x => (IReadOnlyList<CommentDto>)x.Comments);

        return topUsers
            .Select(u => new ActiveUserDto(
                u.UserId,
                u.Username,
                u.Count,
                topPostsByUser.GetValueOrDefault(u.UserId, []),
                latestByUser.GetValueOrDefault(u.UserId, [])))
            .ToList();
    }
}
