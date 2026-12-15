using ClaimBridge.Domain.Entities;
using ClaimBridge.Domain.Enums;
using ClaimBridge.Infrastructure.Identity;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.IntegrationTests;

public sealed class SqlServerSchemaIntegrationTests
{
    private static ClaimBridgeDbContext CreateTestDbContext(string? databaseNameOverride = null)
    {
        var baseConnection = TestEnvHelper.GetDefaultConnectionString();
        if (!string.IsNullOrWhiteSpace(databaseNameOverride))
        {
            baseConnection = baseConnection.Replace(
                "Database=ClaimBridgeDb;",
                $"Database={databaseNameOverride};",
                StringComparison.OrdinalIgnoreCase);
        }

        var options = new DbContextOptionsBuilder<ClaimBridgeDbContext>()
            .UseSqlServer(baseConnection)
            .Options;

        return new ClaimBridgeDbContext(options);
    }

    [Fact]
    public async Task Migrations_ShouldCreateExpectedSchemasPrecisionAndConstraints()
    {
        await using var db = CreateTestDbContext("ClaimBridgeDb_Test");
        await db.Database.MigrateAsync();

        var monetaryColumns = db.Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?))
            .ToList();

        Assert.NotEmpty(monetaryColumns);
        foreach (var prop in monetaryColumns)
        {
            Assert.Equal(18, prop.GetPrecision());
            Assert.Equal(2, prop.GetScale());
        }

        var user = new ApplicationUser
        {
            UserName = $"schema.tester.{Guid.NewGuid():N}@abcassurance.local",
            NormalizedUserName = $"SCHEMA.TESTER.{Guid.NewGuid():N}@ABCASSURANCE.LOCAL",
            Email = $"schema.tester.{Guid.NewGuid():N}@abcassurance.local",
            NormalizedEmail = $"SCHEMA.TESTER.{Guid.NewGuid():N}@ABCASSURANCE.LOCAL",
            EmployeeCode = $"EMP-{Guid.NewGuid():N}"[..16],
            FullName = "Schema Verification User",
            JobTitle = "QA Associate",
            IsActive = true
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var customer = new Customer
        {
            CustomerCode = $"CUST-{Guid.NewGuid():N}"[..16],
            FullName = "Rohan Kulkarni",
            Email = "rohan.kulkarni@example.com",
            Phone = "+91-9876543210",
            Status = CustomerStatus.Active,
            KycStatus = KycStatus.Verified,
            CreatedByUserId = user.Id
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        var invalidPolicy = new InsurancePolicy
        {
            PolicyNumber = $"POL-{Guid.NewGuid():N}"[..16],
            CustomerId = customer.Id,
            Category = PolicyCategory.Motor,
            PlanName = "Comprehensive Motor Shield",
            CoverageAmount = 500000.00m,
            PremiumAmount = 12500.50m,
            StartDate = DateTime.UtcNow.Date,
            ExpiryDate = DateTime.UtcNow.Date.AddDays(-1), // Violates CK_InsurancePolicies_Dates
            Status = PolicyStatus.Active,
            CreatedByUserId = user.Id
        };
        db.InsurancePolicies.Add(invalidPolicy);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
