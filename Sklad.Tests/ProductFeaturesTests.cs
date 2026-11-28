using System.IO;
using System.Text.Json;
using sklad.Models;
using sklad.Services;

namespace sklad.Tests;

public class ProductFeaturesTests : IDisposable
{
    private readonly TempDir _dir = new();
    public void Dispose() => _dir.Dispose();

    private ProductService Create()
    {
        var service = new ProductService(_dir.FullPath, seedDemoData: false);
        if (service.GetCategories().Count == 0) service.AddCategory("Електроніка");
        return service;
    }

    private static Product Sample(string article = "A-1", int quantity = 8) => new()
    {
        Article = article, Name = "Тестовий товар", Price = 25m,
        Quantity = quantity, CategoryId = 1
    };

    [Fact]
    public void AddProduct_SetsCurrentDateAndDoesNotTrustUserDate()
    {
        var service = Create();
        Product product = Sample();
        product.AddedAt = new DateTime(2001, 1, 1);
        DateTime before = DateTime.Now;
        Assert.Null(service.AddProduct(product));
        DateTime after = DateTime.Now;
        DateTime? saved = service.FindByArticle(product.Article)!.AddedAt;
        Assert.True(saved >= before && saved <= after);
    }

    [Fact]
    public void UpdateAndQuantityChange_PreserveOriginalDate()
    {
        var service = Create();
        var item = Sample();
        item.ShelfLifeDays = 365;
        Assert.Null(service.AddProduct(item));
        DateTime? original = service.FindByArticle("A-1")!.AddedAt;
        Product edited = Sample();
        edited.AddedAt = new DateTime(1999, 1, 1);
        edited.Name = "Інша назва";
        edited.ShelfLifeDays = 100;
        Assert.Null(service.UpdateProduct("A-1", edited));
        Assert.True(service.ChangeQuantity("A-1", 1));
        Product result = service.FindByArticle("A-1")!;
        Assert.Equal(original, result.AddedAt);
        Assert.Equal(100, result.ShelfLifeDays);
        Assert.Equal(9, result.Quantity);
    }

    [Fact]
    public void ShelfLife_IsOptional_ButCannotBeZeroOrNegative()
    {
        var service = Create();
        var bad = Sample();
        bad.ShelfLifeDays = 0;
        Assert.NotNull(service.AddProduct(bad));
        bad.ShelfLifeDays = -2;
        Assert.NotNull(service.AddProduct(bad));
        bad.ShelfLifeDays = null;
        Assert.Null(service.AddProduct(bad));
    }

    [Fact]
    public void NewFields_ArePersistedInJsonAndRestored()
    {
        var service = Create();
        var item = Sample();
        item.ShelfLifeDays = 500;
        Assert.Null(service.AddProduct(item));
        var loaded = new ProductService(_dir.FullPath, seedDemoData: false);
        Assert.Equal(500, loaded.FindByArticle("A-1")!.ShelfLifeDays);
        Assert.NotNull(loaded.FindByArticle("A-1")!.AddedAt);
    }

    [Fact]
    public void OldProductJson_WithoutDates_IsReadWithoutInventingDates()
    {
        var service = Create();
        File.WriteAllText(Path.Combine(_dir.FullPath, "products.json"),
            "[{\"Article\":\"OLD\",\"Name\":\"Старий\",\"Price\":12,\"Quantity\":4,\"CategoryId\":1}]");
        var loaded = new ProductService(_dir.FullPath, seedDemoData: false);
        Product old = loaded.FindByArticle("OLD")!;
        Assert.Null(old.AddedAt);
        Assert.Null(old.ShelfLifeDays);
        Assert.Equal("Немає даних", old.AddedAtText);
    }

    [Fact]
    public void StockStatistics_AreBasedOnActualQuantities()
    {
        var service = Create();
        Assert.Null(service.AddProduct(Sample("A-1", 8)));
        Assert.Null(service.AddProduct(Sample("A-2", 0)));
        Assert.Null(service.AddProduct(Sample("A-3", 20)));
        var stats = new WarehouseAnalyticsService().Calculate(
            service.GetProducts(), service.GetCategories());
        Assert.Equal(3, stats.ProductCount);
        Assert.Equal(28L, stats.UnitCount);
        Assert.Equal(700m, stats.CatalogValue);
        Assert.Equal(1, stats.OutOfStockCount);
        Assert.Equal(1, stats.LowStockCount);
        Assert.Equal(3, stats.AddedLast30Days);
        Assert.Equal(2, stats.LowStockProducts.Count);
        Assert.Equal(1, stats.Categories.Count);
        Assert.Equal(28L, stats.Categories[0].UnitCount);
    }

    [Fact]
    public void OldUnknownDate_IsNotCountedAsRecentlyAdded()
    {
        var products = new[]
        {
            new Product { Article = "OLD", AddedAt = null, Quantity = 1, Price = 1 },
            new Product { Article = "NEW", AddedAt = new DateTime(2026, 11, 20), Quantity = 0, Price = 1 }
        };
        var stats = new WarehouseAnalyticsService().Calculate(products,
            new Category[0], new DateTime(2026, 11, 24));
        Assert.Equal(1, stats.AddedLast30Days);
        Assert.Equal(1, stats.OutOfStockCount);
        Assert.Equal(1, stats.LowStockCount);
    }
}
