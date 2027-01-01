using System.Text.Json;

namespace SchoolPortal.Api.Shared.Responses;

/// <summary>
/// Writes every error as an <see cref="ApiResponse{T}"/>: from an endpoint, a failed check, a missing
/// login or a crash. It never shows how the API works inside.
/// </summary>
public sealed class ErrorWriter : IProblemDetailsWriter
{
    public bool CanWrite(ProblemDetailsContext context) => true;

    public async ValueTask WriteAsync(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        var code = problem.Status ?? context.HttpContext.Response.StatusCode;
        var errors = (problem as HttpValidationProblemDetails)?.Errors;
        var message = MessageFor(context.Exception)
            ?? (errors is { Count: > 0 } ? "Some fields are wrong. Correct them and try again." : null)
            ?? problem.Detail ?? MessageFor(code);

        context.HttpContext.Response.StatusCode = code;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ApiResponse<object>(false, message, null) { Errors = errors }, context.HttpContext.RequestAborted);
    }

    private static string? MessageFor(Exception? error) => error switch
    {
        BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => null,
        BadHttpRequestException { InnerException: JsonException json } =>
            $"The request body has a missing or wrong value at {json.Path ?? "$"}.",
        BadHttpRequestException => "The request has a missing or wrong value.",
        Files.FileNotSavedException => Files.FileNotSavedException.ForPeople,
        { } when ErrorHandling.IsDuplicate(error) => "This already exists.",
        { } when ErrorHandling.IsDeadlock(error) =>
            "Somebody else was saving at the same moment, so this was not saved. Try again.",
        _ => null
    };

    public static string MessageFor(int code) => code switch
    {
        StatusCodes.Status401Unauthorized => "Log in first.",
        StatusCodes.Status403Forbidden => "You are not allowed to do this.",
        StatusCodes.Status404NotFound => "Not found.",
        StatusCodes.Status405MethodNotAllowed => "This address does not accept this method.",
        StatusCodes.Status413PayloadTooLarge => "The file is too large.",
        StatusCodes.Status415UnsupportedMediaType => "This type of content is not accepted.",
        StatusCodes.Status429TooManyRequests => "Too many requests. Wait a minute, then try again.",
        StatusCodes.Status503ServiceUnavailable => "The service is not available right now.",
        >= 500 => "Something went wrong. Try again later.",
        _ => "The request is wrong."
    };
}
