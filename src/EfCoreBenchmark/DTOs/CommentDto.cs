namespace EfCoreBenchmark.DTOs;

public sealed record CommentDto(int CommentId, string Text, DateTime CreatedAt, int PostId);
