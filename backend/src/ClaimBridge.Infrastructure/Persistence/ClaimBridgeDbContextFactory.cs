using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ClaimBridge.Infrastructure.Persistence;

public sealed class ClaimBridgeDbContextFactory : IDesignTimeDbContextFactory<ClaimBridgeDbContext>
{
    public ClaimBridgeDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Server=localhost,1433;Database=ClaimBridgeDb;User Id=sa;TrustServerCertificate=True;Encrypt=False;";

        var optionsBuilder = new DbContextOptionsBuilder<ClaimBridgeDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sqlOptions =>
        {
            sqlOptions.MigrationsAssembly(typeof(ClaimBridgeDbContext).Assembly.FullName);
        });

        return new ClaimBridgeDbContext(optionsBuilder.Options);
    }
}
