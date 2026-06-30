using EfCoreBenchmark.Entities;
using Microsoft.EntityFrameworkCore;

namespace EfCoreBenchmark.Data;

public sealed class BloggingContext(DbContextOptions<BloggingContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Post> Posts => Set<Post>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Like> Likes => Set<Like>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureCategory(modelBuilder);
        ConfigureUser(modelBuilder);
        ConfigurePost(modelBuilder);
        ConfigureComment(modelBuilder);
        ConfigureLike(modelBuilder);
    }

    private static void ConfigureCategory(ModelBuilder modelBuilder)
    {
        var category = modelBuilder.Entity<Category>();

        category.ToTable("Categories");
        category.HasKey(c => c.Id);
        category.Property(c => c.Id).ValueGeneratedOnAdd();
        category.Property(c => c.Name).HasMaxLength(128).IsRequired();
        category.HasIndex(c => c.Name).IsUnique();
    }

    private static void ConfigureUser(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<User>();

        user.ToTable("Users");
        user.HasKey(u => u.Id);
        user.Property(u => u.Id).ValueGeneratedOnAdd();
        user.Property(u => u.Username).HasMaxLength(64).IsRequired();
        user.HasIndex(u => u.Username);
    }

    private static void ConfigurePost(ModelBuilder modelBuilder)
    {
        var post = modelBuilder.Entity<Post>();

        post.ToTable("Posts");
        post.HasKey(p => p.Id);
        post.Property(p => p.Id).ValueGeneratedOnAdd();
        post.Property(p => p.Title).HasMaxLength(256).IsRequired();

        post.HasOne(p => p.Category)
            .WithMany(c => c.Posts)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        post.HasOne(p => p.Author)
            .WithMany(u => u.Posts)
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        post.HasIndex(p => p.CategoryId);
        post.HasIndex(p => p.UserId);
    }

    private static void ConfigureComment(ModelBuilder modelBuilder)
    {
        var comment = modelBuilder.Entity<Comment>();

        comment.ToTable("Comments");
        comment.HasKey(c => c.Id);
        comment.Property(c => c.Id).ValueGeneratedOnAdd();
        comment.Property(c => c.Text).HasMaxLength(1024).IsRequired();
        comment.Property(c => c.CreatedAt).HasColumnType("datetime2");

        comment.HasOne(c => c.User)
            .WithMany(u => u.Comments)
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        comment.HasOne(c => c.Post)
            .WithMany(p => p.Comments)
            .HasForeignKey(c => c.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        comment.HasIndex(c => c.UserId);
        comment.HasIndex(c => c.PostId);
        comment.HasIndex(c => c.CreatedAt);
        comment.HasIndex(c => new { c.PostId, c.CreatedAt });
        comment.HasIndex(c => new { c.UserId, c.CreatedAt });
    }

    private static void ConfigureLike(ModelBuilder modelBuilder)
    {
        var like = modelBuilder.Entity<Like>();

        like.ToTable("Likes");
        like.HasKey(l => l.Id);
        like.Property(l => l.Id).ValueGeneratedOnAdd();

        like.HasOne(l => l.User)
            .WithMany()
            .HasForeignKey(l => l.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        like.HasOne(l => l.Post)
            .WithMany(p => p.Likes)
            .HasForeignKey(l => l.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        like.HasIndex(l => l.PostId);
        like.HasIndex(l => new { l.PostId, l.UserId }).IsUnique();
    }
}
