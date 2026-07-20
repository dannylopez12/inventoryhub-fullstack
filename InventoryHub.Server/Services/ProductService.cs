using InventoryHub.Shared.Contracts;
using Microsoft.Extensions.Caching.Memory;

namespace InventoryHub.Server.Services;

/// <summary>
/// Capa de servicio con caché en memoria. El catálogo cambia poco y se pide mucho,
/// así que servirlo desde caché elimina la latencia del repositorio en cada llamada.
/// </summary>
public sealed class ProductService(IProductRepository repository, IMemoryCache cache, ILogger<ProductService> logger)
{
    public const string CacheKey = "productos:todos";
    public static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);

    public (IReadOnlyList<Product> Products, bool FromCache) GetAll()
    {
        if (cache.TryGetValue(CacheKey, out IReadOnlyList<Product>? cached) && cached is not null)
        {
            logger.LogDebug("Catálogo servido desde caché");
            return (cached, true);
        }

        var products = repository.GetAll();
        cache.Set(CacheKey, products, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheDuration,
            Size = 1,
        });

        logger.LogInformation("Catálogo cargado del repositorio y almacenado en caché");
        return (products, false);
    }

    public Product? GetById(int id) => repository.GetById(id);

    public IReadOnlyList<Product> GetByCategory(int categoryId) => repository.GetByCategory(categoryId);

    /// <summary>ETag derivado del contenido: permite responder 304 sin reenviar el cuerpo.</summary>
    public static string ComputeETag(IReadOnlyList<Product> products)
    {
        var hash = new HashCode();
        foreach (var p in products)
        {
            hash.Add(p.Id);
            hash.Add(p.Stock);
            hash.Add(p.Price);
        }
        return $"\"{hash.ToHashCode():x8}\"";
    }
}
