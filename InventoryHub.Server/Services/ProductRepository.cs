using InventoryHub.Shared.Contracts;

namespace InventoryHub.Server.Services;

public interface IProductRepository
{
    IReadOnlyList<Product> GetAll();
    Product? GetById(int id);
    IReadOnlyList<Product> GetByCategory(int categoryId);
}

/// <summary>Catálogo en memoria. Simula la latencia de una base de datos real.</summary>
public sealed class ProductRepository : IProductRepository
{
    private static readonly Category Electronica = new() { Id = 1, Name = "Electrónica" };
    private static readonly Category Accesorios = new() { Id = 2, Name = "Accesorios" };
    private static readonly Category Computo = new() { Id = 3, Name = "Cómputo" };

    private static readonly Supplier TechMx = new()
    { Id = 1, Name = "TechSupply México", Country = "México", LeadTimeDays = 5 };
    private static readonly Supplier GlobalCo = new()
    { Id = 2, Name = "Global Components", Country = "China", LeadTimeDays = 21 };
    private static readonly Supplier IberElec = new()
    { Id = 3, Name = "Iberia Electrónica", Country = "España", LeadTimeDays = 10 };

    private readonly List<Product> _products =
    [
        Build(1, "SKU-1001", "Laptop Pro 14\"", 21_500.00m, 12, Computo, TechMx),
        Build(2, "SKU-1002", "Monitor 27\" 4K", 8_900.00m, 5, Electronica, GlobalCo),
        Build(3, "SKU-1003", "Teclado mecánico RGB", 1_850.00m, 0, Accesorios, TechMx),
        Build(4, "SKU-1004", "Mouse inalámbrico", 649.00m, 48, Accesorios, GlobalCo),
        Build(5, "SKU-1005", "Cable HDMI 2.1 (2 m)", 320.00m, 150, Accesorios, IberElec),
        Build(6, "SKU-1006", "Disco SSD NVMe 1 TB", 2_400.00m, 3, Computo, IberElec),
        Build(7, "SKU-1007", "Audífonos con cancelación", 4_100.00m, 22, Electronica, TechMx),
        Build(8, "SKU-1008", "Webcam 1080p", 1_150.00m, 0, Electronica, GlobalCo),
    ];

    public IReadOnlyList<Product> GetAll()
    {
        Thread.Sleep(120);   // Latencia simulada: hace visible el efecto de la caché.
        return _products;
    }

    public Product? GetById(int id) => _products.FirstOrDefault(p => p.Id == id);

    public IReadOnlyList<Product> GetByCategory(int categoryId) =>
        [.. _products.Where(p => p.Category.Id == categoryId)];

    private static Product Build(
        int id, string sku, string name, decimal price, int stock, Category category, Supplier supplier) =>
        new()
        {
            Id = id,
            Sku = sku,
            Name = name,
            Price = price,
            Stock = stock,
            Category = category,
            Supplier = supplier,
            // El estado se calcula en el servidor: si lo calculara cada cliente,
            // el umbral de "bajo" acabaría siendo distinto en cada pantalla.
            Status = stock switch
            {
                0 => StockStatus.Agotado,
                < 10 => StockStatus.Bajo,
                _ => StockStatus.Disponible,
            },
        };
}
