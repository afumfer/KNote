using System;
using System.Text.Json;
using System.Threading.Tasks;
using KNote.Model;

namespace KNote.Service.Core;

/// <summary>
/// The lists of KNote Atlas kept as JSON in the scope AI of the system values (the candidates of the knowledge base, the terms proposed for
/// the glossary), that the jobs and the people write at the same time: every change is a conditional update, read again if somebody wrote
/// meanwhile. One that can't be read is an empty one.
/// </summary>
internal static class KntAiValues
{
    private const int MaxAttempts = 5;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<string> ReadAsync(IKntService service, string key)
    {
        var res = await service.Repository.SystemValues.GetAsync(KntConst.AiScope, key).ConfigureAwait(false);
        return res.IsValid ? res.Entity?.Value : null;
    }

    /// <summary>Read, change, write if nobody wrote meanwhile; if somebody did, again. change returns false to write nothing. Whether it was
    /// written.</summary>
    public static async Task<bool> UpdateAsync<T>(IKntService service, string key, Func<string, T> read, Func<T, Task<bool>> change)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var stored = await ReadAsync(service, key).ConfigureAwait(false);
            var value = read(stored);
            if (!await change(value).ConfigureAwait(false))
                return false;
            var res = await service.Repository.SystemValues.TryReplaceAsync(KntConst.AiScope, key, stored, JsonSerializer.Serialize(value, JsonOptions))
                .ConfigureAwait(false);
            if (res.IsValid && res.Entity)
                return true;
        }
        return false;
    }

    public static T Deserialize<T>(string json) where T : class, new()
    {
        if (string.IsNullOrWhiteSpace(json))
            return new T();
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions) ?? new T();
        }
        catch (JsonException)
        {
            return new T();
        }
    }
}
