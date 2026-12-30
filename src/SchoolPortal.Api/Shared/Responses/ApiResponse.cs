using System.Text.Json.Serialization;

namespace SchoolPortal.Api.Shared.Responses;

/// <summary>
/// The shape of every JSON answer. Check Status first, then read Data or show Message. Errors is only
/// there when fields in the request are wrong: the field name, and what is wrong with it.
/// </summary>
public sealed record ApiResponse<T>(bool Status, string Message, T? Data)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IDictionary<string, string[]>? Errors { get; init; }
}
