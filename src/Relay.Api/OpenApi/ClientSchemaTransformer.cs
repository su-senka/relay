using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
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

        if (context.JsonTypeInfo.Kind == JsonTypeInfoKind.Object)
            ListOmittedProperties(schema, context.JsonTypeInfo);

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

    /// <summary>
    /// The API writes every property, null or not, except where <see cref="JsonIgnoreAttribute"/> says to leave
    /// it out when null or default. Those are listed in x-omitted-when-empty: the others are always there.
    /// </summary>
    private static void ListOmittedProperties(OpenApiSchema schema, JsonTypeInfo typeInfo)
    {
        var omitted = typeInfo.Properties
            .Where(property => property.AttributeProvider?.GetCustomAttributes(typeof(JsonIgnoreAttribute), inherit: true)
                .OfType<JsonIgnoreAttribute>()
                .Any(attribute => attribute.Condition is JsonIgnoreCondition.WhenWritingNull or JsonIgnoreCondition.WhenWritingDefault) == true)
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToList();
        if (omitted.Count == 0)
            return;

        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        schema.Extensions["x-omitted-when-empty"] = new JsonNodeExtension(new JsonArray([.. omitted.Select(name => (JsonNode)JsonValue.Create(name)!)]));
    }
}
