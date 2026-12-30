using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;

namespace SchoolPortal.Api.Shared.OpenApi;

/// <summary>The API description, and the Swagger page that shows it. Swagger:Enabled turns it on outside development.</summary>
public static class SwaggerSetup
{
    private const string Scheme = "Bearer";

    public static void AddSwagger(this IServiceCollection services) => services.AddOpenApi(options =>
    {
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "School Portal API";
            document.Info.Description =
                "Log in with POST /auth/login, copy accessToken from data, then press Authorize and paste it.";
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[Scheme] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT"
            };
            return Task.CompletedTask;
        });
        // Puts the lock beside every endpoint that needs a login.
        options.AddOperationTransformer((operation, context, _) =>
        {
            if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
                return Task.CompletedTask;
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(Scheme, context.Document)] = []
            });
            return Task.CompletedTask;
        });
    });

    public static void UseSwaggerPage(this WebApplication app) => app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "School Portal API");
        options.DocumentTitle = "School Portal API";
        options.EnablePersistAuthorization();
    });
}
