using System.Diagnostics;
using Bogus;
using EfCoreBenchmark.Entities;
using EfCoreBenchmark.Helpers;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Data;

public sealed record DatasetSize(int Users, int Posts, int Comments, int Likes, int Categories)
{
    public static DatasetSize Default { get; } = new(100_000, 500_000, 2_000_000, 3_000_000, 20);

    public static DatasetSize Small { get; } = new(2_000, 10_000, 60_000, 90_000, 20);
}

public static class SeedData
{
    private const int BatchSize = 50_000;
    private const int RandomSeed = 20240115;
    private const int HistoryDays = 180;

    public static async Task EnsureCreatedAndSeededAsync(
        DbContextFactory factory,
        DatasetSize size,
        CancellationToken cancellationToken = default)
    {
        await using (var context = factory.Create())
        {
            await context.Database.EnsureCreatedAsync(cancellationToken);
            if (await context.Users.AnyAsync(cancellationToken))
            {
                return;
            }
        }

        await SeedAsync(factory, size, cancellationToken);
    }

    private static async Task SeedAsync(
        DbContextFactory factory,
        DatasetSize size,
        CancellationToken cancellationToken)
    {
        Randomizer.Seed = new Random(RandomSeed);
        var faker = new Faker("en");
        var rng = new Random(RandomSeed);
        var now = DateTime.UtcNow;

        Console.WriteLine(
            $"Seeding: {size.Users:N0} users, {size.Posts:N0} posts, " +
            $"{size.Comments:N0} comments, {size.Likes:N0} likes, {size.Categories} categories.");

        await using (var context = factory.Create())
        {
            await context.Categories.AddRangeAsync(BuildCategories(size.Categories, faker), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        var categoryIds = await ReadIdsAsync(factory, c => c.Categories.Select(x => x.Id), cancellationToken);

        await InsertBatchedAsync(factory, GenerateUsers(size.Users, faker), "users", cancellationToken);
        var userIds = await ReadIdsAsync(factory, c => c.Users.Select(x => x.Id), cancellationToken);

        await InsertBatchedAsync(
            factory,
            GeneratePosts(size.Posts, userIds, categoryIds, faker, rng),
            "posts",
            cancellationToken);
        var postIds = await ReadIdsAsync(factory, c => c.Posts.Select(x => x.Id), cancellationToken);

        await InsertBatchedAsync(
            factory,
            GenerateComments(size.Comments, userIds, postIds, faker, rng, now),
            "comments",
            cancellationToken);

        await InsertBatchedAsync(
            factory,
            GenerateLikes(size.Likes, userIds, postIds, rng),
            "likes",
            cancellationToken);

        Console.WriteLine("Seeding complete.");
    }

    private static List<Category> BuildCategories(int count, Faker faker)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Category.DotNet };
        var categories = new List<Category> { new() { Name = Category.DotNet } };

        var suffix = 0;
        while (categories.Count < count)
        {
            var name = $"{faker.Hacker.Noun()}-{suffix++}";
            if (names.Add(name))
            {
                categories.Add(new Category { Name = name });
            }
        }

        return categories;
    }

    private static IEnumerable<User> GenerateUsers(int count, Faker faker)
    {
        for (var i = 0; i < count; i++)
        {
            yield return new User { Username = $"{faker.Internet.UserName()}_{i}" };
        }
    }

    private static IEnumerable<Post> GeneratePosts(
        int count,
        IReadOnlyList<int> userIds,
        IReadOnlyList<int> categoryIds,
        Faker faker,
        Random rng)
    {
        for (var i = 0; i < count; i++)
        {
            yield return new Post
            {
                Title = faker.Lorem.Sentence(6),
                UserId = userIds[rng.Next(userIds.Count)],
                CategoryId = categoryIds[rng.Next(categoryIds.Count)]
            };
        }
    }

    private static IEnumerable<Comment> GenerateComments(
        int count,
        IReadOnlyList<int> userIds,
        IReadOnlyList<int> postIds,
        Faker faker,
        Random rng,
        DateTime now)
    {
        for (var i = 0; i < count; i++)
        {
            var createdAt = now
                .AddDays(-rng.Next(0, HistoryDays))
                .AddSeconds(-rng.Next(0, 86_400));

            yield return new Comment
            {
                Text = faker.Lorem.Sentence(),
                CreatedAt = createdAt,
                UserId = userIds[rng.Next(userIds.Count)],
                PostId = postIds[rng.Next(postIds.Count)]
            };
        }
    }

    private static IEnumerable<Like> GenerateLikes(
        int count,
        IReadOnlyList<int> userIds,
        IReadOnlyList<int> postIds,
        Random rng)
    {
        if (postIds.Count == 0)
        {
            yield break;
        }

        var basePerPost = count / postIds.Count;
        var remainder = count % postIds.Count;

        for (var index = 0; index < postIds.Count; index++)
        {
            var likesForPost = basePerPost + (index < remainder ? 1 : 0);
            likesForPost = Math.Min(likesForPost, userIds.Count);
            if (likesForPost <= 0)
            {
                continue;
            }

            var chosen = new HashSet<int>(likesForPost);
            while (chosen.Count < likesForPost)
            {
                chosen.Add(userIds[rng.Next(userIds.Count)]);
            }

            foreach (var userId in chosen)
            {
                yield return new Like { PostId = postIds[index], UserId = userId };
            }
        }
    }

    private static async Task<List<int>> ReadIdsAsync(
        DbContextFactory factory,
        Func<BloggingContext, IQueryable<int>> selector,
        CancellationToken cancellationToken)
    {
        await using var context = factory.Create();
        return await selector(context).ToListAsync(cancellationToken);
    }

    private static async Task InsertBatchedAsync<T>(
        DbContextFactory factory,
        IEnumerable<T> entities,
        string label,
        CancellationToken cancellationToken)
        where T : class
    {
        var stopwatch = Stopwatch.StartNew();
        long total = 0;

        await using var context = factory.Create();
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        var batch = new List<T>(BatchSize);
        foreach (var entity in entities)
        {
            batch.Add(entity);
            if (batch.Count < BatchSize)
            {
                continue;
            }

            total += await SaveBatchAsync(context, batch, cancellationToken);
            batch.Clear();
            Console.WriteLine($"  {label}: {total:N0} rows ({stopwatch.ThroughputPerSecond(total):N0}/s)");
        }

        if (batch.Count > 0)
        {
            total += await SaveBatchAsync(context, batch, cancellationToken);
        }

        stopwatch.Stop();
        Console.WriteLine($"  {label}: {total:N0} rows in {stopwatch.Elapsed.TotalSeconds:N1}s");
    }

    private static async Task<int> SaveBatchAsync<T>(
        BloggingContext context,
        List<T> batch,
        CancellationToken cancellationToken)
        where T : class
    {
        await context.AddRangeAsync(batch, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        context.ChangeTracker.Clear();
        return batch.Count;
    }
}
