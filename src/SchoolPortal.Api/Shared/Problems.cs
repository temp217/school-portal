namespace SchoolPortal.Api.Shared;

/// <summary>Short ways to return the standard error format.</summary>
public static class Problems
{
    public const string NoCurrentTerm = "The school has no current term. The head or proprietor must set one.";

    public static ProblemHttpResult BadRequest(string message) => TypedResults.Problem(message, statusCode: 400);
    public static ProblemHttpResult Unauthorized(string message) => TypedResults.Problem(message, statusCode: 401);
    public static ProblemHttpResult NotFound(string message) => TypedResults.Problem(message, statusCode: 404);
    public static ProblemHttpResult Conflict(string message) => TypedResults.Problem(message, statusCode: 409);
    public static ProblemHttpResult TooManyTries() =>
        TypedResults.Problem("Too many tries. Wait 15 minutes, then try again.", statusCode: 429);
}
