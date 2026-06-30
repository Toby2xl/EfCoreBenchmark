using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EfCoreBenchmark.Data;

public sealed class DbContextFactory : IDesignTimeDbContextFactory<BloggingContext>
{
    public const string DefaultConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;" +
        "Database=EfCoreBenchmark;" +
        "Trusted_Connection=True;" +
        "MultipleActiveResultSets=True;" +
        "TrustServerCertificate=True";

    private readonly string _connectionString;
    private readonly bool _enableSqlLogging;

    public DbContextFactory()
        : this(DefaultConnectionString, enableSqlLogging: false)
    {
    }

    public DbContextFactory(string connectionString, bool enableSqlLogging = false)
    {
        _connectionString = connectionString;
        _enableSqlLogging = enableSqlLogging;
    }

    public BloggingContext Create()
    {
        var builder = new DbContextOptionsBuilder<BloggingContext>();
        Configure(builder, _connectionString, _enableSqlLogging);
        return new BloggingContext(builder.Options);
    }

    public BloggingContext CreateDbContext(string[] args) => Create();

    private static void Configure(
        DbContextOptionsBuilder builder,
        string connectionString,
        bool enableSqlLogging)
    {
        UseProvider(builder, connectionString);

        if (enableSqlLogging)
        {
            builder.LogTo(Console.WriteLine, Microsoft.Extensions.Logging.LogLevel.Information);
            builder.EnableSensitiveDataLogging();
        }
    }

    private static void UseProvider(DbContextOptionsBuilder builder, string connectionString) =>
        builder.UseSqlServer(connectionString, sql => sql.CommandTimeout(600));
}
