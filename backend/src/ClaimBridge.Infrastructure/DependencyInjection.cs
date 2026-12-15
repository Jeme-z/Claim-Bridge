using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using ClaimBridge.Application.Admin;
using ClaimBridge.Application.Approvals;
using ClaimBridge.Application.Audit;
using ClaimBridge.Application.Auth;
using ClaimBridge.Application.Cases;
using ClaimBridge.Application.Claims;
using ClaimBridge.Application.Common.Options;
using ClaimBridge.Application.Customers;
using ClaimBridge.Application.Documents;
using ClaimBridge.Application.Health;
using ClaimBridge.Application.Policies;
using ClaimBridge.Application.Reporting;
using ClaimBridge.Application.Support;
using ClaimBridge.Infrastructure.Admin;
using ClaimBridge.Infrastructure.Approvals;
using ClaimBridge.Infrastructure.Audit;
using ClaimBridge.Infrastructure.Auth;
using ClaimBridge.Infrastructure.Cases;
using ClaimBridge.Infrastructure.Claims;
using ClaimBridge.Infrastructure.Customers;
using ClaimBridge.Infrastructure.Documents;
using ClaimBridge.Infrastructure.Health;
using ClaimBridge.Infrastructure.Identity;
using ClaimBridge.Infrastructure.Persistence;
using ClaimBridge.Infrastructure.Policies;
using ClaimBridge.Infrastructure.Reporting;
using ClaimBridge.Infrastructure.Support;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ClaimBridge.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<CorsOptions>(configuration.GetSection(CorsOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.SectionName));

        services.AddMemoryCache();

        services.AddDbContext<ClaimBridgeDbContext>((sp, options) =>
        {
            var currentConfig = sp.GetRequiredService<IConfiguration>();
            var connectionString = currentConfig.GetConnectionString("DefaultConnection");

            options.UseSqlServer(
                string.IsNullOrWhiteSpace(connectionString)
                    ? "Server=localhost,1433;Database=ClaimBridgeDb;Encrypt=False;TrustServerCertificate=True;"
                    : connectionString,
                sqlOptions =>
                {
                    sqlOptions.MigrationsAssembly(typeof(ClaimBridgeDbContext).Assembly.FullName);
                    sqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
                });
        });

        services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 10;
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = true;

            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        })
        .AddEntityFrameworkStores<ClaimBridgeDbContext>()
        .AddDefaultTokenProviders();

        // Override Identity's cookie defaults so API endpoints always authenticate/challenge with JWT Bearer.
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((jwtBearerOptions, jwtOptionsAccessor) =>
            {
                var jwt = jwtOptionsAccessor.Value;
                var keyBytes = string.IsNullOrWhiteSpace(jwt.Secret) || jwt.Secret.Length < 32
                    ? RandomNumberGenerator.GetBytes(32)
                    : Encoding.UTF8.GetBytes(jwt.Secret);

                jwtBearerOptions.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                jwtBearerOptions.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var userIdRaw = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                        if (!int.TryParse(userIdRaw, out var userId))
                        {
                            context.Fail("Missing user identifier claim.");
                            return;
                        }

                        var cache = context.HttpContext.RequestServices.GetRequiredService<IMemoryCache>();
                        var cacheKey = AuthService.UserActiveCacheKey(userId);
                        if (!cache.TryGetValue(cacheKey, out bool isActive))
                        {
                            var db = context.HttpContext.RequestServices.GetRequiredService<ClaimBridgeDbContext>();
                            isActive = await db.Users
                                .AsNoTracking()
                                .Where(u => u.Id == userId)
                                .Select(u => u.IsActive)
                                .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

                            cache.Set(cacheKey, isActive, TimeSpan.FromSeconds(30));
                        }

                        if (!isActive)
                        {
                            context.Fail("User account is deactivated.");
                        }
                    }
                };
            });

        services.AddScoped<JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IDepartmentService, DepartmentService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<IRoleAdminService, RoleAdminService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IPolicyService, PolicyService>();
        services.AddScoped<IClaimService, ClaimService>();
        services.AddScoped<IDocumentStorageService, RoutingDocumentStorageService>();
        services.AddScoped<IDocumentService, DocumentService>();
        services.AddScoped<ICaseService, CaseService>();
        services.AddScoped<IApprovalService, ApprovalService>();
        services.AddScoped<ISupportService, SupportService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<ISystemSettingService, SystemSettingService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IReportingService, ReportingService>();
        services.AddScoped<IHealthStatusService, HealthStatusService>();

        return services;
    }
}
