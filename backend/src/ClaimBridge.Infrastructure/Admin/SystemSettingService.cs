using System.Text.Json;
using ClaimBridge.Application.Admin;
using ClaimBridge.Domain.Common;
using ClaimBridge.Domain.Entities;
using ClaimBridge.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimBridge.Infrastructure.Admin;

public sealed class SystemSettingService : ISystemSettingService
{
    private readonly ClaimBridgeDbContext _dbContext;

    public SystemSettingService(ClaimBridgeDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<SystemSettingDto>> GetAllAsync(CancellationToken ct = default)
    {
        return await _dbContext.SystemSettings
            .AsNoTracking()
            .OrderBy(s => s.Key)
            .Select(s => new SystemSettingDto(s.Key, s.Value, s.Description, s.UpdatedByUserId, s.UpdatedAt))
            .ToListAsync(ct);
    }

    public async Task<SystemSettingDto> UpdateAsync(
        string key,
        UpdateSystemSettingRequest request,
        int actorUserId,
        string? ipAddress,
        CancellationToken ct = default)
    {
        var setting = await _dbContext.SystemSettings.FirstOrDefaultAsync(s => s.Key == key, ct)
            ?? throw new NotFoundException($"System setting '{key}' was not found.", "setting_not_found");

        var oldValue = setting.Value;
        var now = DateTime.UtcNow;
        setting.Value = request.Value.Trim();
        if (request.Description is not null)
        {
            setting.Description = request.Description.Trim();
        }
        setting.UpdatedByUserId = actorUserId;
        setting.UpdatedAt = now;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "SystemSettingUpdated",
            EntityType = "SystemSetting",
            EntityId = setting.Key,
            OldValuesJson = JsonSerializer.Serialize(new { Value = oldValue }),
            NewValuesJson = JsonSerializer.Serialize(new { Value = setting.Value }),
            IpAddress = ipAddress,
            OccurredAt = now
        });

        await _dbContext.SaveChangesAsync(ct);
        return new SystemSettingDto(setting.Key, setting.Value, setting.Description, setting.UpdatedByUserId, setting.UpdatedAt);
    }
}
