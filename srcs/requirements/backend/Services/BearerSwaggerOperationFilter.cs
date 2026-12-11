using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace backend.Services;

public sealed class BearerSwaggerOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var path = context.ApiDescription.RelativePath;
        // Enrollment actions validate their dedicated JWT directly in the controller.
        var requiresEnrollmentToken =
            string.Equals(path, "api/Auth/2fa/setup", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(path, "api/Auth/2fa/enable", StringComparison.OrdinalIgnoreCase);

        if (requiresEnrollmentToken ||
            context.ApiDescription.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any())
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, context.Document)] = []
            });
        }
    }
}
