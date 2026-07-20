using System.Text.Json;
using System.Text.Json.Serialization;

namespace InventoryHub.Shared.Contracts;

/// <summary>
/// Opciones de serialización compartidas. Cliente y servidor usan exactamente las
/// mismas: fue la causa raíz del primer fallo de integración, cuando el servidor
/// enviaba camelCase y el cliente deserializaba con PascalCase y obtenía nulos.
/// </summary>
public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };
}
