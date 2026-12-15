using FluentValidation;

namespace ClaimBridge.Application.Admin;

public sealed record DepartmentDto(
    int Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt);

public sealed record CreateDepartmentRequest(string Code, string Name, string? Description);

public sealed record UpdateDepartmentRequest(string Name, string? Description, bool IsActive);

public sealed record EmployeeListItemDto(
    int Id,
    string EmployeeCode,
    string FullName,
    string Email,
    string JobTitle,
    int? DepartmentId,
    string? DepartmentName,
    bool IsActive,
    IReadOnlyList<string> Roles,
    DateTime CreatedAt,
    DateTime? LastLoginAt);

public sealed record CreateEmployeeRequest(
    string EmployeeCode,
    string FullName,
    string Email,
    string Password,
    string JobTitle,
    int? DepartmentId,
    IReadOnlyList<string> Roles);

public sealed record UpdateEmployeeRequest(
    string FullName,
    string JobTitle,
    int? DepartmentId,
    IReadOnlyList<string> Roles);

public sealed record UpdateEmployeeStatusRequest(bool IsActive);

public sealed record RoleDto(
    int Id,
    string Name,
    string? Description,
    IReadOnlyList<string> Permissions);

public sealed record UpdateRolePermissionsRequest(IReadOnlyList<string> Permissions);

public sealed class CreateDepartmentRequestValidator : AbstractValidator<CreateDepartmentRequest>
{
    public CreateDepartmentRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(300);
    }
}

public sealed class UpdateDepartmentRequestValidator : AbstractValidator<UpdateDepartmentRequest>
{
    public UpdateDepartmentRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(300);
    }
}

public sealed class CreateEmployeeRequestValidator : AbstractValidator<CreateEmployeeRequest>
{
    public CreateEmployeeRequestValidator()
    {
        RuleFor(x => x.EmployeeCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(200);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(10).MaximumLength(128);
        RuleFor(x => x.JobTitle).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Roles).NotEmpty();
    }
}

public sealed class UpdateEmployeeRequestValidator : AbstractValidator<UpdateEmployeeRequest>
{
    public UpdateEmployeeRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.JobTitle).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Roles).NotEmpty();
    }
}
