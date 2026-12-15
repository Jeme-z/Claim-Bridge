using FluentValidation;

namespace ClaimBridge.Application.Admin;

public sealed record SystemSettingDto(
    string Key,
    string Value,
    string? Description,
    int? UpdatedByUserId,
    DateTime UpdatedAt);

public sealed record UpdateSystemSettingRequest(string Value, string? Description);

public interface ISystemSettingService
{
    Task<IReadOnlyList<SystemSettingDto>> GetAllAsync(CancellationToken ct = default);
    Task<SystemSettingDto> UpdateAsync(string key, UpdateSystemSettingRequest request, int actorUserId, string? ipAddress, CancellationToken ct = default);
}

public sealed class UpdateSystemSettingRequestValidator : AbstractValidator<UpdateSystemSettingRequest>
{
    public UpdateSystemSettingRequestValidator()
    {
        RuleFor(x => x.Value).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Description).MaximumLength(400);
    }
}
