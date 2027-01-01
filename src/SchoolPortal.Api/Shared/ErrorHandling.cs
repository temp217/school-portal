using Npgsql;
using SchoolPortal.Api.Shared.Responses;

namespace SchoolPortal.Api.Shared;

/// <summary>Decides the status code of each error. <see cref="ErrorWriter"/> writes the answer.</summary>
public static class ErrorHandling
{
    public static void AddErrorHandling(this IServiceCollection services)
    {
        // Let the handler below answer, so a wrong value in the body gets a message in every environment.
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        // Before AddProblemDetails, because the first writer that can answer is the one that does.
        services.AddSingleton<IProblemDetailsWriter, ErrorWriter>();
        services.AddProblemDetails();
    }

    public static void UseErrorHandling(this WebApplication app)
    {
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            StatusCodeSelector = error => error switch
            {
                BadHttpRequestException bad => bad.StatusCode,
                // The unique indexes decide who wins when two requests pass the checks at the same time.
                _ when IsDuplicate(error) || IsDeadlock(error) => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status500InternalServerError
            }
        });
        // Gives a body to answers that have only a code, such as 401, 403 and 404.
        app.UseStatusCodePages();
    }

    public static bool IsDuplicate(Exception error) =>
        error is DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } };

    /// <summary>Two saves waited for each other, and PostgreSQL stopped this one. Nothing of it was saved.</summary>
    public static bool IsDeadlock(Exception error) =>
        (error as PostgresException ?? error.InnerException as PostgresException)?.SqlState
            == PostgresErrorCodes.DeadlockDetected;
}
