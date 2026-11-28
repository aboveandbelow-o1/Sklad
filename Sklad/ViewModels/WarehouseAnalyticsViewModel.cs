using System.Collections.ObjectModel;
using sklad.Helpers;
using sklad.Models;
using sklad.Services;

namespace sklad.ViewModels;

// Показує статистику залишків; при повторному відкритті розділу вона обчислюється знову.
public class WarehouseAnalyticsViewModel : ViewModelBase
{
    public WarehouseAnalyticsViewModel(ProductService productService)
    {
        WarehouseStatistics stats = new WarehouseAnalyticsService().Calculate(
            productService.GetProducts(), productService.GetCategories());

        ProductCount = stats.ProductCount;
        CategoryCount = stats.CategoryCount;
        UnitCount = stats.UnitCount;
        CatalogValue = stats.CatalogValue;
        OutOfStockCount = stats.OutOfStockCount;
        LowStockCount = stats.LowStockCount;
        AddedLast30Days = stats.AddedLast30Days;
        Categories = new ObservableCollection<WarehouseCategoryStat>(stats.Categories);
        LowStockProducts = new ObservableCollection<Product>(stats.LowStockProducts);
        UpdatedAt = DateTime.Now;
    }

    public int ProductCount { get; }
    public int CategoryCount { get; }
    public long UnitCount { get; }
    public decimal CatalogValue { get; }
    public int OutOfStockCount { get; }
    public int LowStockCount { get; }
    public int AddedLast30Days { get; }
    public DateTime UpdatedAt { get; }
    public ObservableCollection<WarehouseCategoryStat> Categories { get; }
    public ObservableCollection<Product> LowStockProducts { get; }
}
