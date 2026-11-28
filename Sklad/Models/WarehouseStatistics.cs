namespace sklad.Models;

// Показники лише поточного стану складу, без статистики попиту.
public class WarehouseStatistics
{
    public int ProductCount { get; set; }
    public int CategoryCount { get; set; }
    public long UnitCount { get; set; }
    public decimal CatalogValue { get; set; }
    public int OutOfStockCount { get; set; }
    public int LowStockCount { get; set; }
    public int AddedLast30Days { get; set; }
    public List<WarehouseCategoryStat> Categories { get; set; } = new();
    public List<Product> LowStockProducts { get; set; } = new();
}
