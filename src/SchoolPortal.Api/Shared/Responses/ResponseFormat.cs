using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;

namespace SchoolPortal.Api.Shared.Responses;

/// <summary>
/// Puts every successful answer in <see cref="ApiResponse{T}"/>, so endpoints return only their data.
/// Errors get the same shape in <see cref="ErrorWriter"/>. Files are sent as they are.
/// </summary>
public static class ResponseFormat
{
    private const string Success = "Success";

    public static RouteGroupBuilder WithResponseFormat(this RouteGroupBuilder group)
    {
        group.AddEndpointFilter(async (context, next) => Wrap(await next(context)));
        ((IEndpointConventionBuilder)group).Finally(endpoint => Describe(endpoint.Metadata));
        return group;
    }

    private static object? Wrap(object? result)
    {
        while (result is INestedHttpResult union)
            result = union.Result;

        return result switch
        {
            // An answer with no content cannot carry a body, so it becomes a 200.
            NoContent => Answer(StatusCodes.Status200OK, null),
            IValueHttpResult { Value: ProblemDetails } => result,
            IValueHttpResult found => Answer(
                (found as IStatusCodeHttpResult)?.StatusCode ?? StatusCodes.Status200OK, found.Value),
            _ => result
        };
    }

    private static JsonHttpResult<ApiResponse<object>> Answer(int code, object? data) =>
        TypedResults.Json(new ApiResponse<object>(code < 400, code < 400 ? Success : ErrorWriter.MessageFor(code), data),
            statusCode: code);

    /// <summary>Shows the same shape in Swagger, with the real type of Data.</summary>
    private static void Describe(IList<object> metadata)
    {
        for (var i = 0; i < metadata.Count; i++)
        {
            if (metadata[i] is not IProducesResponseTypeMetadata answer)
                continue;
            var code = answer.StatusCode == StatusCodes.Status204NoContent ? StatusCodes.Status200OK : answer.StatusCode;
            var data = answer.Type is null || answer.Type == typeof(void) ? typeof(object) : answer.Type;
            metadata[i] = new ProducesResponseTypeMetadata(
                code, typeof(ApiResponse<>).MakeGenericType(data), ["application/json"]);
        }
    }
}
