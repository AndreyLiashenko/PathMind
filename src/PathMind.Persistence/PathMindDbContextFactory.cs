using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PathMind.Persistence;

public sealed class PathMindDbContextFactory : IDesignTimeDbContextFactory<PathMindDbContext>
{
    public PathMindDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PathMindDbContext>()
            .UseNpgsql("Host=localhost;Port=5432;Database=pathmind;Username=pathmind;Password=pathmind")
            .Options;

        return new PathMindDbContext(options);
    }
}
