namespace EfCoreBenchmark.Entities;

public class Category
{
    public const string DotNet = ".NET";

    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public ICollection<Post> Posts { get; set; } = new List<Post>();
}
