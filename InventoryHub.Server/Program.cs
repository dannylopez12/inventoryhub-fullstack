using System.Net.Mime;
using System.Text.Json.Serialization;
using InventoryHub.Server.Services;
using InventoryHub.Shared.Contracts;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.ResponseCompression;

var builder = WebApplication.CreateBuilder(args);

const string ClientCors = "cliente-blazor";

// --- Integración front-end / back-end ---
// El cliente Blazor corre en otro origen, así que sin esta política el navegador
// bloquea la respuesta aunque la API haya respondido 200.
builder.Services.AddCors(options => options.AddPolicy(ClientCors, policy => policy
    .WithOrigins(builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
                 ?? ["http://localhost:5002"])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders("ETag")));   // Sin exponerla, el cliente no puede leer el ETag.

// Mismas opciones JSON que el cliente: evita el desajuste de nombres de propiedad.
builder.Services.Configure<JsonOptions>(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// --- Rendimiento ---
builder.Services.AddMemoryCache(options => options.SizeLimit = 128);
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat([MediaTypeNames.Application.Json]);
});

builder.Services.AddSingleton<IProductRepository, ProductRepository>();
builder.Services.AddScoped<ProductService>();

var app = builder.Build();

// Convierte cualquier excepción no controlada en el mismo envoltorio JSON que el
// resto de la API, para que el cliente no tenga que manejar dos formatos de error.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Error no controlado en {Path}", context.Request.Path);
        if (context.Response.HasStarted) throw;

        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(
            ApiResponse<object>.Fail("ERROR_INTERNO", "Ocurrió un error inesperado al procesar la petición."));
    }
});

app.UseResponseCompression();
app.UseCors(ClientCors);

// --- Endpoints ---
app.MapGet("/api/productlist", (ProductService service, HttpContext http) =>
{
    var (products, fromCache) = service.GetAll();
    var etag = ProductService.ComputeETag(products);

    // Si el cliente ya tiene esta versión, se responde 304 sin cuerpo.
    if (http.Request.Headers.IfNoneMatch.ToString() == etag)
        return Results.StatusCode(StatusCodes.Status304NotModified);

    http.Response.Headers.ETag = etag;
    http.Response.Headers.CacheControl = "public, max-age=60";

    return Results.Ok(ApiResponse<IReadOnlyList<Product>>.Ok(products, new ResponseMeta
    {
        Count = products.Count,
        FromCache = fromCache,
    }));
});

app.MapGet("/api/productlist/{id:int}", (int id, ProductService service) =>
{
    var product = service.GetById(id);

    return product is null
        ? Results.NotFound(ApiResponse<Product>.Fail("NO_ENCONTRADO", $"No existe un producto con id {id}."))
        : Results.Ok(ApiResponse<Product>.Ok(product));
});

app.MapGet("/api/productlist/categoria/{categoryId:int}", (int categoryId, ProductService service) =>
{
    var products = service.GetByCategory(categoryId);

    return products.Count == 0
        ? Results.NotFound(ApiResponse<IReadOnlyList<Product>>.Fail(
            "CATEGORIA_VACIA", $"No hay productos en la categoría {categoryId}."))
        : Results.Ok(ApiResponse<IReadOnlyList<Product>>.Ok(
            products, new ResponseMeta { Count = products.Count }));
});

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();

// Expuesto para las pruebas de integración con WebApplicationFactory.
public partial class Program;
