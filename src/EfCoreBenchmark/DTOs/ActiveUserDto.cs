namespace EfCoreBenchmark.DTOs;

public sealed record ActiveUserDto(
    int UserId,
    string Username,
    int CommentCount,
    IReadOnlyList<PostDto> TopPosts,
    IReadOnlyList<CommentDto> LatestComments);
