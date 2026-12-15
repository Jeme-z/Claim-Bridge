using ClaimBridge.Application.Common.Options;
using ClaimBridge.Application.Documents;
using ClaimBridge.Domain.Authorization;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Infrastructure.Identity;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ClaimBridge.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedIdentityAndOrgAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ClaimBridgeDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var seedOptions = scope.ServiceProvider.GetRequiredService<IOptions<SeedOptions>>().Value;
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseSeeder");

        await SeedDepartmentsAsync(dbContext, ct);
        await SeedRolesAndPermissionsAsync(dbContext, roleManager, ct);
        await SeedSystemSettingsAsync(dbContext, ct);

        if (seedOptions.Enabled && !string.IsNullOrWhiteSpace(seedOptions.DemoPassword))
        {
            await SeedDemoEmployeesAsync(dbContext, userManager, seedOptions.DemoPassword, logger, ct);
            var storageService = scope.ServiceProvider.GetService<IDocumentStorageService>();
            await DemoOperationsSeeder.SeedAsync(dbContext, storageService, logger, ct);
        }
    }

    private static async Task SeedDepartmentsAsync(ClaimBridgeDbContext dbContext, CancellationToken ct)
    {
        var defaults = new[]
        {
            ("OPS-CLM", "Claims Operations", "Intake, review, and lifecycle management of insurance claims."),
            ("OPS-KYC", "KYC & Documentation", "Customer identity verification and claim document validation."),
            ("OPS-FIN", "Financial Operations", "Payout approvals, audit compliance, and MIS reporting."),
            ("OPS-CS", "Customer Support", "Policyholder inquiries, tickets, and service resolution."),
            ("IT-ADM", "System Administration", "User accounts, role governance, and platform configuration.")
        };

        foreach (var (code, name, description) in defaults)
        {
            if (!await dbContext.Departments.AnyAsync(d => d.Code == code, ct))
            {
                dbContext.Departments.Add(new Department
                {
                    Code = code,
                    Name = name,
                    Description = description,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        await dbContext.SaveChangesAsync(ct);
    }

    private static async Task SeedRolesAndPermissionsAsync(
        ClaimBridgeDbContext dbContext,
        RoleManager<ApplicationRole> roleManager,
        CancellationToken ct)
    {
        foreach (var (roleName, description) in RoleNames.All)
        {
            var role = await roleManager.FindByNameAsync(roleName);
            if (role is null)
            {
                role = new ApplicationRole { Name = roleName, Description = description };
                await roleManager.CreateAsync(role);
            }

            if (Permissions.DefaultRolePermissions.TryGetValue(roleName, out var defaultPerms))
            {
                var existingPerms = await dbContext.RolePermissions
                    .Where(rp => rp.RoleId == role.Id)
                    .Select(rp => rp.PermissionKey)
                    .ToListAsync(ct);

                var missing = defaultPerms
                    .Except(existingPerms, StringComparer.Ordinal)
                    .Select(p => new RolePermission
                    {
                        RoleId = role.Id,
                        PermissionKey = p,
                        CreatedAt = DateTime.UtcNow
                    })
                    .ToList();

                if (missing.Count > 0)
                {
                    dbContext.RolePermissions.AddRange(missing);
                    await dbContext.SaveChangesAsync(ct);
                }
            }
        }
    }

    private static async Task SeedDemoEmployeesAsync(
        ClaimBridgeDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        string demoPassword,
        ILogger logger,
        CancellationToken ct)
    {
        var departments = await dbContext.Departments.ToDictionaryAsync(d => d.Code, d => d.Id, ct);

        var demoEmployees = new[]
        {
            ("EMP-1001", "Arjun Mehta", "admin@abcassurance.local", "System Administrator", "IT-ADM", RoleNames.SystemAdmin),
            ("EMP-1002", "Priya Nair", "manager@abcassurance.local", "Operations Manager", "OPS-CLM", RoleNames.OperationsManager),
            ("EMP-1003", "Siddharth Rao", "claims@abcassurance.local", "Insurance Claims Executive", "OPS-CLM", RoleNames.ClaimsExecutive),
            ("EMP-1004", "Ananya Deshmukh", "docs@abcassurance.local", "Documentation Executive", "OPS-KYC", RoleNames.DocumentationExecutive),
            ("EMP-1005", "Vikram Joshi", "kyc@abcassurance.local", "KYC Operations Executive", "OPS-KYC", RoleNames.KycExecutive),
            ("EMP-1006", "Neha Kapoor", "backoffice@abcassurance.local", "Back Office Executive", "OPS-CLM", RoleNames.BackOfficeExecutive),
            ("EMP-1007", "Karthik Iyer", "finance@abcassurance.local", "Financial Operations Analyst", "OPS-FIN", RoleNames.FinancialAnalyst),
            ("EMP-1008", "Meera Krishnan", "support@abcassurance.local", "Customer Service Associate", "OPS-CS", RoleNames.CustomerServiceAssociate)
        };

        foreach (var (code, fullName, email, jobTitle, deptCode, roleName) in demoEmployees)
        {
            var existing = await userManager.FindByEmailAsync(email);
            if (existing is not null)
            {
                continue;
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                EmployeeCode = code,
                FullName = fullName,
                JobTitle = jobTitle,
                DepartmentId = departments.GetValueOrDefault(deptCode),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var created = await userManager.CreateAsync(user, demoPassword);
            if (!created.Succeeded)
            {
                logger.LogWarning("Could not seed demo employee {Email}: {Errors}",
                    email, string.Join("; ", created.Errors.Select(e => e.Description)));
                continue;
            }

            await userManager.AddToRoleAsync(user, roleName);
        }
    }

    private static async Task SeedSystemSettingsAsync(ClaimBridgeDbContext dbContext, CancellationToken ct)
    {
        var defaults = new[]
        {
            ("Organization.Name", "ABC Assurance Services Pvt. Ltd.", "Demo organization display name."),
            ("Documents.MaxUploadSizeMb", "10", "Maximum document upload size in megabytes."),
            ("Operations.DefaultCaseSlaHours", "48", "Default target SLA resolution window for operational cases."),
            ("Security.AccessTokenMinutes", "15", "Short-lived JWT access token lifetime in minutes.")
        };

        foreach (var (key, value, desc) in defaults)
        {
            if (!await dbContext.SystemSettings.AnyAsync(s => s.Key == key, ct))
            {
                dbContext.SystemSettings.Add(new SystemSetting
                {
                    Key = key,
                    Value = value,
                    Description = desc,
                    UpdatedAt = DateTime.UtcNow
                });
            }
        }

        await dbContext.SaveChangesAsync(ct);
    }
}
