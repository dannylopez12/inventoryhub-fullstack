using System.Net;
using System.Net.Http.Json;
using InventoryHub.Shared.Contracts;

namespace InventoryHub.Client.Services;

public record FetchResult<T>(bool Success, T? Data, string? ErrorMessage, bool FromCache = false);

/// <summary>
/// Cliente HTTP tipado hacia la API. Concentra aquí la deserialización, el manejo
/// de errores y la caché para que los componentes solo se ocupen de mostrar datos.
/// </summary>
public sealed class ProductApiClient(HttpClient http, ILogger<ProductApiClient> logger)
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(30);

    private List<Product>? _cached;
    private DateTimeOffset _cachedAt;

    /// <param name="forceRefresh">Ignora la caché del cliente y vuelve a pedir a la API.</param>
    public async Task<FetchResult<List<Product>>> GetProductsAsync(
        bool forceRefresh = false, CancellationToken ct = default)
    {
        if (!forceRefresh && _cached is not null && DateTimeOffset.UtcNow - _cachedAt < CacheDuration)
            return new FetchResult<List<Product>>(true, _cached, null, FromCache: true);

        try
        {
            // Las opciones JSON son las mismas que usa el servidor (proyecto Shared).
            var response = await http.GetAsync("api/productlist", ct);

            if (!response.IsSuccessStatusCode)
                return new FetchResult<List<Product>>(false, null, await DescribeErrorAsync(response, ct));

            var payload = await response.Content.ReadFromJsonAsync<ApiResponse<List<Product>>>(
                JsonDefaults.Options, ct);

            // Una respuesta 200 con cuerpo vacío o mal formado deserializa a null:
            // hay que comprobarlo o el componente revienta con NullReferenceException.
            if (payload is null)
                return new FetchResult<List<Product>>(false, null, "La API devolvió una respuesta vacía.");

            if (!payload.Success || payload.Data is null)
                return new FetchResult<List<Product>>(false, null,
                    payload.Error?.Message ?? "La API devolvió una respuesta sin datos.");

            _cached = payload.Data;
            _cachedAt = DateTimeOffset.UtcNow;
            return new FetchResult<List<Product>>(true, payload.Data, null, payload.Meta.FromCache);
        }
        catch (HttpRequestException ex)
        {
            // Caso típico: el back-end no está levantado o CORS bloqueó la respuesta.
            logger.LogError(ex, "No se pudo contactar la API");
            return new FetchResult<List<Product>>(false, null,
                "No se pudo contactar el servidor. Verifique que el back-end esté en ejecución.");
        }
        catch (TaskCanceledException)
        {
            return new FetchResult<List<Product>>(false, null, "La petición tardó demasiado y se canceló.");
        }
        catch (NotSupportedException ex)
        {
            logger.LogError(ex, "Formato de respuesta no soportado");
            return new FetchResult<List<Product>>(false, null, "La API devolvió un formato inesperado.");
        }
    }

    private static async Task<string> DescribeErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var payload = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(JsonDefaults.Options, ct);
            if (payload?.Error is not null)
                return $"{payload.Error.Code}: {payload.Error.Message}";
        }
        catch (Exception)
        {
            // El cuerpo del error no siempre es JSON (p. ej. un 502 de un proxy).
        }

        return response.StatusCode switch
        {
            HttpStatusCode.NotFound => "El recurso solicitado no existe.",
            HttpStatusCode.InternalServerError => "El servidor encontró un error interno.",
            _ => $"La API respondió {(int)response.StatusCode} {response.ReasonPhrase}.",
        };
    }
}
