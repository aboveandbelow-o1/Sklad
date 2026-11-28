namespace sklad.Models;

// Підсумок залишків для однієї категорії.
public class WarehouseCategoryStat
{
    public string CategoryName { get; set; } = string.Empty;
    public int ProductCount { get; set; }
    public long UnitCount { get; set; }
    public decimal CatalogValue { get; set; }
}
