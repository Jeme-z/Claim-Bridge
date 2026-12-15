using System.Text.Json;
using ClaimBridge.Application.Admin;
using ClaimBridge.Domain.Authorization;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Infrastructure.Auth;
using ClaimBridge.Infrastructure.Identity;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ClaimBridge.Infrastructure.Admin;

public sealed class DepartmentService : IDepartmentService
{
    private readonly ClaimBridgeDbContext _dbContext;

    public DepartmentService(ClaimBridgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct = default)
    {
        return await _dbContext.Departments
            .AsNoTracking()
            .OrderBy(d => d.Name)
            .Select(d => new DepartmentDto(d.Id, d.Code, d.Name, d.Description, d.IsActive, d.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<DepartmentDto> CreateAsync(
        CreateDepartmentRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var name = request.Name.Trim();

        var exists = await _dbContext.Departments
            .AnyAsync(d => d.Code == code || d.Name == name, ct);
        if (exists)
        {
            throw new ConflictException("A department with the same code or name already exists.", "duplicate_department");
        }

        var department = new Department
        {
            Code = code,
            Name = name,
            Description = request.Description?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Departments.Add(department);
        await _dbContext.SaveChangesAsync(ct);

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "DepartmentCreated",
            EntityType = "Department",
            EntityId = department.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { department.Code, department.Name }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(ct);

        return new DepartmentDto(
            department.Id,
            department.Code,
            department.Name,
            department.Description,
            department.IsActive,
            department.CreatedAt);
    }

    public async Task<DepartmentDto> UpdateAsync(
        int id,
        UpdateDepartmentRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var department = await _dbContext.Departments.FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new NotFoundException("Department not found.", "department_not_found");

        var trimmedName = request.Name.Trim();
        var duplicateName = await _dbContext.Departments
            .AnyAsync(d => d.Id != id && d.Name == trimmedName, ct);
        if (duplicateName)
        {
            throw new ConflictException("Another department already uses that name.", "duplicate_department_name");
        }

        department.Name = trimmedName;
        department.Description = request.Description?.Trim();
        department.IsActive = request.IsActive;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "DepartmentUpdated",
            EntityType = "Department",
            EntityId = department.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { department.Name, department.IsActive }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(ct);

        return new DepartmentDto(
            department.Id,
            department.Code,
            department.Name,
            department.Description,
            department.IsActive,
            department.CreatedAt);
    }
}

public sealed class UserAdminService : IUserAdminService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly ClaimBridgeDbContext _dbContext;
    private readonly IMemoryCache _cache;

    public UserAdminService(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        ClaimBridgeDbContext dbContext,
        IMemoryCache cache)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _dbContext = dbContext;
        _cache = cache;
    }

    public async Task<IReadOnlyList<EmployeeListItemDto>> GetAllAsync(
        string? search,
        int? departmentId,
        bool? isActive,
        CancellationToken ct = default)
    {
        var query = _userManager.Users
            .AsNoTracking()
            .Include(u => u.Department)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u =>
                u.FullName.Contains(term) ||
                u.EmployeeCode.Contains(term) ||
                (u.Email != null && u.Email.Contains(term)));
        }

        if (departmentId.HasValue)
        {
            query = query.Where(u => u.DepartmentId == departmentId.Value);
        }

        if (isActive.HasValue)
        {
            query = query.Where(u => u.IsActive == isActive.Value);
        }

        var users = await query.OrderBy(u => u.FullName).ToListAsync(ct);
        var userIds = users.Select(u => u.Id).ToList();

        var rolesByUser = await (
            from ur in _dbContext.UserRoles
            join r in _dbContext.Roles on ur.RoleId equals r.Id
            where userIds.Contains(ur.UserId)
            select new { ur.UserId, RoleName = r.Name! })
            .ToListAsync(ct);

        var roleLookup = rolesByUser
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.RoleName).OrderBy(n => n).ToList());

        return users.Select(u => new EmployeeListItemDto(
            u.Id,
            u.EmployeeCode,
            u.FullName,
            u.Email ?? string.Empty,
            u.JobTitle,
            u.DepartmentId,
            u.Department?.Name,
            u.IsActive,
            roleLookup.GetValueOrDefault(u.Id, Array.Empty<string>()),
            u.CreatedAt,
            u.LastLoginAt)).ToList();
    }

    public async Task<EmployeeListItemDto> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var user = await _userManager.Users
            .AsNoTracking()
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new NotFoundException("Employee account not found.", "user_not_found");

        var roles = (await _userManager.GetRolesAsync(user)).OrderBy(r => r).ToList();

        return new EmployeeListItemDto(
            user.Id,
            user.EmployeeCode,
            user.FullName,
            user.Email ?? string.Empty,
            user.JobTitle,
            user.DepartmentId,
            user.Department?.Name,
            user.IsActive,
            roles,
            user.CreatedAt,
            user.LastLoginAt);
    }

    public async Task<EmployeeListItemDto> CreateAsync(
        CreateEmployeeRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var employeeCode = request.EmployeeCode.Trim().ToUpperInvariant();
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _userManager.Users.AnyAsync(u => u.EmployeeCode == employeeCode, ct))
        {
            throw new ConflictException("Employee code already exists.", "duplicate_employee_code");
        }

        if (await _userManager.FindByEmailAsync(email) is not null)
        {
            throw new ConflictException("An account with this email already exists.", "duplicate_email");
        }

        await ValidateDepartmentAndRolesAsync(request.DepartmentId, request.Roles, ct);

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            EmployeeCode = employeeCode,
            FullName = request.FullName.Trim(),
            JobTitle = request.JobTitle.Trim(),
            DepartmentId = request.DepartmentId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            throw new BusinessRuleException(
                string.Join("; ", createResult.Errors.Select(e => e.Description)),
                "user_creation_failed");
        }

        var roleResult = await _userManager.AddToRolesAsync(user, request.Roles.Distinct());
        if (!roleResult.Succeeded)
        {
            throw new BusinessRuleException(
                string.Join("; ", roleResult.Errors.Select(e => e.Description)),
                "role_assignment_failed");
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "EmployeeCreated",
            EntityType = "User",
            EntityId = user.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { user.EmployeeCode, user.Email, Roles = request.Roles }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(ct);

        return await GetByIdAsync(user.Id, ct);
    }

    public async Task<EmployeeListItemDto> UpdateAsync(
        int id,
        UpdateEmployeeRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(id.ToString())
            ?? throw new NotFoundException("Employee account not found.", "user_not_found");

        await ValidateDepartmentAndRolesAsync(request.DepartmentId, request.Roles, ct);

        user.FullName = request.FullName.Trim();
        user.JobTitle = request.JobTitle.Trim();
        user.DepartmentId = request.DepartmentId;

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            throw new BusinessRuleException(
                string.Join("; ", updateResult.Errors.Select(e => e.Description)),
                "user_update_failed");
        }

        var existingRoles = await _userManager.GetRolesAsync(user);
        var desiredRoles = request.Roles.Distinct(StringComparer.Ordinal).ToList();

        var toRemove = existingRoles.Except(desiredRoles, StringComparer.Ordinal).ToList();
        var toAdd = desiredRoles.Except(existingRoles, StringComparer.Ordinal).ToList();

        if (toRemove.Count > 0)
        {
            await _userManager.RemoveFromRolesAsync(user, toRemove);
        }

        if (toAdd.Count > 0)
        {
            await _userManager.AddToRolesAsync(user, toAdd);
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "EmployeeUpdated",
            EntityType = "User",
            EntityId = user.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { user.FullName, user.JobTitle, user.DepartmentId, Roles = desiredRoles }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });
        await _dbContext.SaveChangesAsync(ct);

        return await GetByIdAsync(user.Id, ct);
    }

    public async Task<EmployeeListItemDto> SetActiveStatusAsync(
        int id,
        bool isActive,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        if (id == actorUserId && !isActive)
        {
            throw new BusinessRuleException("Administrators cannot deactivate their own active account.", "cannot_deactivate_self");
        }

        var user = await _userManager.FindByIdAsync(id.ToString())
            ?? throw new NotFoundException("Employee account not found.", "user_not_found");

        user.IsActive = isActive;
        await _userManager.UpdateAsync(user);
        _cache.Set(AuthService.UserActiveCacheKey(user.Id), isActive, TimeSpan.FromSeconds(30));

        if (!isActive)
        {
            var now = DateTime.UtcNow;
            var activeSessions = await _dbContext.UserSessions
                .Where(s => s.UserId == user.Id && s.RevokedAt == null)
                .ToListAsync(ct);

            foreach (var session in activeSessions)
            {
                session.RevokedAt = now;
            }
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = isActive ? "EmployeeActivated" : "EmployeeDeactivated",
            EntityType = "User",
            EntityId = user.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { IsActive = isActive }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(ct);
        return await GetByIdAsync(user.Id, ct);
    }

    public async Task RevokeAllSessionsAsync(int id, int actorUserId, string? ipAddress, CancellationToken ct = default)
    {
        var userExists = await _userManager.Users.AnyAsync(u => u.Id == id, ct);
        if (!userExists)
        {
            throw new NotFoundException("Employee account not found.", "user_not_found");
        }

        var now = DateTime.UtcNow;
        var activeSessions = await _dbContext.UserSessions
            .Where(s => s.UserId == id && s.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var session in activeSessions)
        {
            session.RevokedAt = now;
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "EmployeeSessionsRevoked",
            EntityType = "User",
            EntityId = id.ToString(),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await _dbContext.SaveChangesAsync(ct);
    }

    private async Task ValidateDepartmentAndRolesAsync(
        int? departmentId,
        IReadOnlyList<string> roles,
        CancellationToken ct)
    {
        if (departmentId.HasValue)
        {
            var deptExists = await _dbContext.Departments.AnyAsync(d => d.Id == departmentId.Value && d.IsActive, ct);
            if (!deptExists)
            {
                throw new BusinessRuleException("Selected department does not exist or is inactive.", "invalid_department");
            }
        }

        foreach (var role in roles.Distinct(StringComparer.Ordinal))
        {
            if (!await _roleManager.RoleExistsAsync(role))
            {
                throw new BusinessRuleException($"Role '{role}' does not exist.", "invalid_role");
            }
        }
    }
}

public sealed class RoleAdminService : IRoleAdminService
{
    private readonly ClaimBridgeDbContext _dbContext;

    public RoleAdminService(ClaimBridgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<RoleDto>> GetAllAsync(CancellationToken ct = default)
    {
        var roles = await _dbContext.Roles.AsNoTracking().OrderBy(r => r.Name).ToListAsync(ct);
        var rolePermissions = await _dbContext.RolePermissions.AsNoTracking().ToListAsync(ct);

        var lookup = rolePermissions
            .GroupBy(rp => rp.RoleId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.PermissionKey).OrderBy(p => p).ToList());

        return roles.Select(r => new RoleDto(
            r.Id,
            r.Name ?? string.Empty,
            r.Description,
            lookup.GetValueOrDefault(r.Id, Array.Empty<string>()))).ToList();
    }

    public async Task<RoleDto> UpdatePermissionsAsync(
        int roleId,
        UpdateRolePermissionsRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var role = await _dbContext.Roles.FirstOrDefaultAsync(r => r.Id == roleId, ct)
            ?? throw new NotFoundException("Role not found.", "role_not_found");

        var validSet = Permissions.All.ToHashSet(StringComparer.Ordinal);
        var desired = request.Permissions.Distinct(StringComparer.Ordinal).ToList();

        var unknown = desired.Where(p => !validSet.Contains(p)).ToList();
        if (unknown.Count > 0)
        {
            throw new BusinessRuleException(
                $"Unknown permissions: {string.Join(", ", unknown)}",
                "invalid_permissions");
        }

        if (role.Name == RoleNames.SystemAdmin && !desired.Contains(Permissions.RolesManage))
        {
            throw new BusinessRuleException(
                "SystemAdmin role must retain 'roles.manage' permission.",
                "cannot_lock_out_admin");
        }

        var existing = await _dbContext.RolePermissions
            .Where(rp => rp.RoleId == roleId)
            .ToListAsync(ct);

        var existingKeys = existing.Select(x => x.PermissionKey).ToHashSet(StringComparer.Ordinal);
        var toRemove = existing.Where(x => !desired.Contains(x.PermissionKey)).ToList();
        var toAdd = desired.Where(k => !existingKeys.Contains(k))
            .Select(k => new RolePermission { RoleId = roleId, PermissionKey = k, CreatedAt = DateTime.UtcNow })
            .ToList();

        if (toRemove.Count > 0)
        {
            _dbContext.RolePermissions.RemoveRange(toRemove);
        }

        if (toAdd.Count > 0)
        {
            _dbContext.RolePermissions.AddRange(toAdd);
        }

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "RolePermissionsUpdated",
            EntityType = "Role",
            EntityId = role.Id.ToString(),
            NewValuesJson = JsonSerializer.Serialize(new { Role = role.Name, Permissions = desired }),
            IpAddress = ipAddress,
            OccurredAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(ct);

        return new RoleDto(
            role.Id,
            role.Name ?? string.Empty,
            role.Description,
            desired.OrderBy(p => p).ToList());
    }
}
