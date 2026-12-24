using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Relay.Api.OpenApi;

/// <summary>
/// Makes the document describe what the client actually sends and gets, so types generated from it are exact.
/// The JSON options aren't changed; only their description is.
/// </summary>
public sealed class ClientSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        DropNumbersAsStrings(schema);

        var type = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
        if (type.IsEnum && schema.Enum is not { Count: > 0 })
            DescribeIntegerEnum(schema, type);

        return Task.CompletedTask;
    }

    /// <summary>
    /// The web defaults also read a number from a string, so every number is described as "integer or a string
    /// matching a pattern". The client always sends numbers.
    /// </summary>
    private static void DropNumbersAsStrings(OpenApiSchema schema)
    {
        if (schema.Type is not { } type || schema.Pattern is null || !type.HasFlag(JsonSchemaType.String))
            return;
        if (!type.HasFlag(JsonSchemaType.Integer) && !type.HasFlag(JsonSchemaType.Number))
            return;

        schema.Type = type & ~JsonSchemaType.String;
        schema.Pattern = null;
    }

    /// <summary>Enums go over the wire as numbers: list the values, and their names in x-enum-varnames.</summary>
    private static void DescribeIntegerEnum(OpenApiSchema schema, Type type)
    {
        var names = Enum.GetNames(type);
        schema.Enum = [.. names.Select(name => (JsonNode)JsonValue.Create(Convert.ToInt64(Enum.Parse(type, name)))!)];
        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        schema.Extensions["x-enum-varnames"] = new JsonNodeExtension(new JsonArray([.. names.Select(name => (JsonNode)JsonValue.Create(name)!)]));
    }
}
