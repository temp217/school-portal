using System.Text.Json;
using Npgsql;

namespace SchoolPortal.Api.Shared;

/// <summary>Turns errors into the standard format, without showing how the API works inside.</summary>
public static class ErrorHandling
{
    public static void AddErrorHandling(this IServiceCollection services)
    {
        // Let the handler below answer, so a wrong value in the body gets a message in every environment.
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Detail = context.Exception switch
            {
                BadHttpRequestException { InnerException: JsonException json } =>
                    $"The request body has a missing or wrong value at {json.Path ?? "$"}.",
                BadHttpRequestException => "The request has a missing or wrong value.",
                { } error when IsDuplicate(error) => "This already exists.",
                _ => context.ProblemDetails.Detail
            };
        });
    }

    public static void UseErrorHandling(this WebApplication app) => app.UseExceptionHandler(new ExceptionHandlerOptions
    {
        StatusCodeSelector = error => error switch
        {
            BadHttpRequestException bad => bad.StatusCode,
            // The unique indexes decide who wins when two requests pass the checks at the same time.
            _ when IsDuplicate(error) => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError
        }
    });

    private static bool IsDuplicate(Exception error) =>
        error is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } };
}
