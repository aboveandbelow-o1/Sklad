using sklad.Models;

namespace sklad.Services;

// Аналізує поточні залишки, не оцінюючи продажі або прибутковість.
public class WarehouseAnalyticsService
{
    public const int LowStockThreshold = 10;

    public WarehouseStatistics Calculate(IEnumerable<Product> products,
        IEnumerable<Category> categories, DateTime? now = null)
    {
        List<Product> items = products.ToList();
        List<Category> groups = categories.ToList();
        DateTime currentTime = now ?? DateTime.Now;

        return new WarehouseStatistics
        {
            ProductCount = items.Count,
            CategoryCount = groups.Count,
            UnitCount = items.Sum(p => (long)p.Quantity),
            CatalogValue = items.Sum(p => p.Price * p.Quantity),
            OutOfStockCount = items.Count(p => p.Quantity == 0),
            LowStockCount = items.Count(p => p.Quantity > 0 && p.Quantity <= LowStockThreshold),
            AddedLast30Days = items.Count(p => p.AddedAt.HasValue &&
                p.AddedAt.Value >= currentTime.AddDays(-30) && p.AddedAt.Value <= currentTime),
            LowStockProducts = items.Where(p => p.Quantity <= LowStockThreshold)
                .OrderBy(p => p.Quantity).ThenBy(p => p.Name).ToList(),
            Categories = groups.Select(c =>
            {
                List<Product> list = items.Where(p => p.CategoryId == c.Id).ToList();
                return new WarehouseCategoryStat
                {
                    CategoryName = c.Name,
                    ProductCount = list.Count,
                    UnitCount = list.Sum(p => (long)p.Quantity),
                    CatalogValue = list.Sum(p => p.Price * p.Quantity)
                };
            }).OrderBy(c => c.CategoryName).ToList()
        };
    }
}
