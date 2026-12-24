using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.OpenApi;

namespace Relay.Api.OpenApi;

/// <summary>Schema names in the OpenAPI document.</summary>
public static class SchemaReferenceIds
{
    /// <summary>
    /// The default names <c>FieldChange&lt;int&gt;</c> and <c>FieldChange&lt;int?&gt;</c> both FieldChangeOfint, so one
    /// schema stands for both and loses the null. A generic with a nullable argument gets "OrNull" on its name.
    /// </summary>
    public static string? Create(JsonTypeInfo typeInfo)
    {
        var id = OpenApiOptions.CreateDefaultSchemaReferenceId(typeInfo);
        var type = typeInfo.Type;
        if (id is null || !type.IsConstructedGenericType || Nullable.GetUnderlyingType(type) is not null)
            return id;

        return type.GetGenericArguments().Any(argument => Nullable.GetUnderlyingType(argument) is not null) ? id + "OrNull" : id;
    }
}
