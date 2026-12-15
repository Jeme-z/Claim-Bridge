namespace ClaimBridge.Application.Admin;

public interface IDepartmentService
{
    Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct = default);
    Task<DepartmentDto> CreateAsync(CreateDepartmentRequest request, int actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<DepartmentDto> UpdateAsync(int id, UpdateDepartmentRequest request, int actorUserId, string? ipAddress, CancellationToken ct = default);
}

public interface IUserAdminService
{
    Task<IReadOnlyList<EmployeeListItemDto>> GetAllAsync(string? search, int? departmentId, bool? isActive, CancellationToken ct = default);
    Task<EmployeeListItemDto> GetByIdAsync(int id, CancellationToken ct = default);
    Task<EmployeeListItemDto> CreateAsync(CreateEmployeeRequest request, int actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<EmployeeListItemDto> UpdateAsync(int id, UpdateEmployeeRequest request, int actorUserId, string? ipAddress, CancellationToken ct = default);
    Task<EmployeeListItemDto> SetActiveStatusAsync(int id, bool isActive, int actorUserId, string? ipAddress, CancellationToken ct = default);
    Task RevokeAllSessionsAsync(int id, int actorUserId, string? ipAddress, CancellationToken ct = default);
}

public interface IRoleAdminService
{
    Task<IReadOnlyList<RoleDto>> GetAllAsync(CancellationToken ct = default);
    Task<RoleDto> UpdatePermissionsAsync(int roleId, UpdateRolePermissionsRequest request, int actorUserId, string? ipAddress, CancellationToken ct = default);
}
