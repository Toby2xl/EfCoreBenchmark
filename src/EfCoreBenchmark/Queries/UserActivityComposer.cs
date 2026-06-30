using EfCoreBenchmark.DTOs;

namespace EfCoreBenchmark.Queries;

internal readonly record struct CommentFact(
    int UserId,
    string Username,
    int CommentId,
    string Text,
    DateTime CreatedAt,
    int PostId,
    string PostTitle,
    int PostLikeCount);

internal static class UserActivityComposer
{
    public const int TopUserCount = 5;
    public const int TopPostCount = 3;
    public const int LatestCommentCount = 2;
    public const int RecentWindowDays = 7;

    public static DateTime RecentCutoffUtc() => DateTime.UtcNow.AddDays(-RecentWindowDays);

    public static List<ActiveUserDto> Compose(IEnumerable<CommentFact> facts) =>
        facts
            .GroupBy(f => new { f.UserId, f.Username })
            .Select(group => new
            {
                group.Key.UserId,
                group.Key.Username,
                Facts = group.ToList()
            })
            .OrderByDescending(user => user.Facts.Count)
            .ThenBy(user => user.UserId)
            .Take(TopUserCount)
            .Select(user => new ActiveUserDto(
                user.UserId,
                user.Username,
                user.Facts.Count,
                ComposeTopPosts(user.Facts),
                ComposeLatestComments(user.Facts)))
            .ToList();

    private static IReadOnlyList<PostDto> ComposeTopPosts(IEnumerable<CommentFact> facts) =>
        facts
            .GroupBy(f => new { f.PostId, f.PostTitle, f.PostLikeCount })
            .Select(post => new PostDto(post.Key.PostId, post.Key.PostTitle, post.Key.PostLikeCount))
            .OrderByDescending(post => post.LikeCount)
            .ThenBy(post => post.PostId)
            .Take(TopPostCount)
            .ToList();

    private static IReadOnlyList<CommentDto> ComposeLatestComments(IEnumerable<CommentFact> facts) =>
        facts
            .OrderByDescending(f => f.CreatedAt)
            .ThenByDescending(f => f.CommentId)
            .Take(LatestCommentCount)
            .Select(f => new CommentDto(f.CommentId, f.Text, f.CreatedAt, f.PostId))
            .ToList();
}
