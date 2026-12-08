using System;
using System.Text.Json;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Service.Core;

/// <summary>Where the suggested relations are (KNote Atlas, stage 3b, B7): AI_RELATIONS_STATE, in SystemValues (scope AI), never noted.</summary>
internal static class KntRelationsState
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<RelationsStateDto> ReadAsync(IKntService service)
    {
        var res = await service.Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiRelationsStateKey);
        var json = res.IsValid ? res.Entity?.Value : null;
        if (string.IsNullOrWhiteSpace(json))
            return new RelationsStateDto();

        try
        {
            return JsonSerializer.Deserialize<RelationsStateDto>(json, JsonOptions) ?? new RelationsStateDto();
        }
        catch (JsonException)
        {
            return new RelationsStateDto();
        }
    }

    public static async Task<Result> WriteAsync(IKntService service, RelationsStateDto state)
    {
        var value = JsonSerializer.Serialize(state, JsonOptions);
        var resStored = await service.Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiRelationsStateKey);
        var stored = resStored.IsValid ? resStored.Entity : null;
        if (stored?.Value == value)
            return new Result();

        return stored != null
            ? await service.Repository.SystemValues.UpdateAsync(new SystemValueDto
            {
                SystemValueId = stored.SystemValueId, Scope = KntConst.AiScope, Key = KntConst.AiRelationsStateKey, Value = value
            })
            : await service.Repository.SystemValues.AddAsync(new SystemValueDto
            {
                SystemValueId = Guid.NewGuid(), Scope = KntConst.AiScope, Key = KntConst.AiRelationsStateKey, Value = value
            });
    }
}
