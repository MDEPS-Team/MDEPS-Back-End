using Microsoft.EntityFrameworkCore;
using vantagePMO_platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;

namespace vantagePMO_platform.Tests.Support;

internal static class TestDb
{
    // A unique store per test prevents data leaking between parallel test cases.
    public static AppDbContext Create() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
}
