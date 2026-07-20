namespace InventoryHub.Shared.Contracts;

/// <summary>
/// Producto del inventario. La categoría y el proveedor van anidados en lugar de
/// planos, para que el front-end no tenga que hacer una segunda llamada por cada uno.
/// </summary>
public class Product
{
    public int Id { get; set; }
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public required Category Category { get; set; }
    public required Supplier Supplier { get; set; }

    /// <summary>Calculado en el servidor para que todos los clientes usen el mismo criterio.</summary>
    public StockStatus Status { get; set; }

    public decimal TotalValue => Price * Stock;
}

public class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }
}

public class Supplier
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Country { get; set; }
    public int LeadTimeDays { get; set; }
}

public enum StockStatus
{
    Agotado,
    Bajo,
    Disponible,
}
