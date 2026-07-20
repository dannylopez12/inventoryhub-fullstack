using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using InventoryHub.Shared.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace InventoryHub.Tests;

/// <summary>
/// Prueba la comunicación real front-end / back-end: se levanta la API completa y
/// se consume con las mismas opciones JSON que usa el cliente Blazor.
/// </summary>
public class IntegrationTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private HttpClient Client() => factory.CreateClient();

    // ---------- Estructura JSON ----------

    [Fact]
    public async Task La_respuesta_usa_el_envoltorio_ApiResponse()
    {
        var payload = await Client().GetFromJsonAsync<ApiResponse<List<Product>>>(
            "/api/productlist", JsonDefaults.Options);

        Assert.NotNull(payload);
        Assert.True(payload!.Success);
        Assert.Null(payload.Error);
        Assert.NotNull(payload.Data);
        Assert.Equal(payload.Data!.Count, payload.Meta.Count);
    }

    [Fact]
    public async Task El_JSON_sale_en_camelCase()
    {
        var json = await Client().GetStringAsync("/api/productlist");

        Assert.Contains("\"success\"", json);
        Assert.Contains("\"leadTimeDays\"", json);
        Assert.DoesNotContain("\"Success\"", json);
        Assert.DoesNotContain("\"LeadTimeDays\"", json);
    }

    [Fact]
    public async Task Cada_producto_trae_categoria_y_proveedor_anidados()
    {
        var root = JsonDocument.Parse(await Client().GetStringAsync("/api/productlist")).RootElement;
        var first = root.GetProperty("data")[0];

        // El objetivo del anidamiento: el front-end no necesita llamadas extra.
        Assert.Equal(JsonValueKind.Object, first.GetProperty("category").ValueKind);
        Assert.Equal(JsonValueKind.Object, first.GetProperty("supplier").ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(first.GetProperty("category").GetProperty("name").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(first.GetProperty("supplier").GetProperty("country").GetString()));
    }

    [Fact]
    public async Task Los_enum_se_serializan_como_texto_no_como_numero()
    {
        var json = await Client().GetStringAsync("/api/productlist");

        // Un 0 crudo obligaría al cliente a conocer el orden del enum.
        Assert.Contains("\"status\":\"", json);
    }

    [Fact]
    public async Task El_cliente_Blazor_deserializa_la_respuesta_sin_perder_campos()
    {
        var payload = await Client().GetFromJsonAsync<ApiResponse<List<Product>>>(
            "/api/productlist", JsonDefaults.Options);

        var product = payload!.Data!.First();

        Assert.NotEqual(0, product.Id);
        Assert.False(string.IsNullOrWhiteSpace(product.Sku));
        Assert.False(string.IsNullOrWhiteSpace(product.Name));
        Assert.NotNull(product.Category);
        Assert.NotNull(product.Supplier);
        Assert.Equal(product.Price * product.Stock, product.TotalValue);
    }

    [Fact]
    public async Task El_estado_de_stock_lo_calcula_el_servidor()
    {
        var payload = await Client().GetFromJsonAsync<ApiResponse<List<Product>>>(
            "/api/productlist", JsonDefaults.Options);

        foreach (var p in payload!.Data!)
        {
            var esperado = p.Stock switch
            {
                0 => StockStatus.Agotado,
                < 10 => StockStatus.Bajo,
                _ => StockStatus.Disponible,
            };
            Assert.Equal(esperado, p.Status);
        }
    }

    // ---------- Errores ----------

    [Fact]
    public async Task Un_id_inexistente_devuelve_404_con_el_mismo_envoltorio()
    {
        var response = await Client().GetAsync("/api/productlist/9999");
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<Product>>(JsonDefaults.Options);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False(payload!.Success);
        Assert.Equal("NO_ENCONTRADO", payload.Error!.Code);
        Assert.Null(payload.Data);
    }

    [Fact]
    public async Task Una_categoria_vacia_devuelve_404_con_codigo_de_error()
    {
        var response = await Client().GetAsync("/api/productlist/categoria/99");
        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<List<Product>>>(JsonDefaults.Options);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("CATEGORIA_VACIA", payload!.Error!.Code);
    }

    [Fact]
    public async Task Un_id_no_numerico_no_coincide_con_la_ruta()
    {
        var response = await Client().GetAsync("/api/productlist/abc");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Rendimiento ----------

    [Fact]
    public async Task La_segunda_llamada_se_sirve_desde_la_cache()
    {
        var client = Client();
        await client.GetAsync("/api/productlist");

        var payload = await client.GetFromJsonAsync<ApiResponse<List<Product>>>(
            "/api/productlist", JsonDefaults.Options);

        Assert.True(payload!.Meta.FromCache);
    }

    [Fact]
    public async Task La_respuesta_incluye_ETag_y_Cache_Control()
    {
        var response = await Client().GetAsync("/api/productlist");

        Assert.NotNull(response.Headers.ETag);
        Assert.NotNull(response.Headers.CacheControl);
        Assert.Equal(TimeSpan.FromSeconds(60), response.Headers.CacheControl!.MaxAge);
    }

    [Fact]
    public async Task Repetir_la_peticion_con_el_mismo_ETag_devuelve_304_sin_cuerpo()
    {
        var client = Client();
        var first = await client.GetAsync("/api/productlist");
        var etag = first.Headers.ETag!.ToString();

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/productlist");
        request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        var second = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
        Assert.Empty(await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task La_cache_hace_la_segunda_llamada_mas_rapida()
    {
        var client = Client();

        var cold = System.Diagnostics.Stopwatch.StartNew();
        await client.GetAsync("/api/productlist");
        cold.Stop();

        var warm = System.Diagnostics.Stopwatch.StartNew();
        await client.GetAsync("/api/productlist");
        warm.Stop();

        // El repositorio simula 120 ms de latencia; la caché debe eliminarlos.
        Assert.True(warm.ElapsedMilliseconds < cold.ElapsedMilliseconds,
            $"Con caché: {warm.ElapsedMilliseconds} ms; sin caché: {cold.ElapsedMilliseconds} ms");
    }

    // ---------- CORS ----------

    [Fact]
    public async Task El_preflight_CORS_autoriza_al_origen_del_cliente()
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/productlist");
        request.Headers.Add("Origin", "http://localhost:5002");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await Client().SendAsync(request);

        Assert.True(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Un_origen_no_autorizado_no_recibe_cabecera_CORS()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/productlist");
        request.Headers.Add("Origin", "http://sitio-malicioso.com");

        var response = await Client().SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task El_ETag_queda_expuesto_al_navegador()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/productlist");
        request.Headers.Add("Origin", "http://localhost:5002");

        var response = await Client().SendAsync(request);

        // Sin Access-Control-Expose-Headers el JavaScript del cliente no ve el ETag.
        Assert.Contains("ETag", string.Join(",", response.Headers.GetValues("Access-Control-Expose-Headers")));
    }

    [Fact]
    public async Task El_endpoint_de_salud_responde()
    {
        var response = await Client().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
