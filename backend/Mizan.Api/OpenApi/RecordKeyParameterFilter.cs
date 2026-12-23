using System.Reflection;
using Microsoft.OpenApi;
using Mizan.Api.Routing;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Mizan.Api.OpenApi;

/// <summary>
/// A <see cref="RecordKeyAttribute{T}"/> parameter binds to an id but takes a slug as well (#317), so the document
/// shows it as a plain string, not a uuid.
/// </summary>
public sealed class RecordKeyParameterFilter : IParameterFilter
{
    public void Apply(IOpenApiParameter parameter, ParameterFilterContext context)
    {
        if (parameter is not OpenApiParameter writable) return;
        if (context.ParameterInfo?.GetCustomAttributes().OfType<IRecordKeyParameter>().FirstOrDefault() is not { } key) return;

        writable.Schema = new OpenApiSchema { Type = JsonSchemaType.String };
        writable.Description = $"The {key.RecordType.Name.ToLowerInvariant()}'s slug or id.";
    }
}
