using sklad.Models;
using sklad.Services;

namespace sklad.Tests;

public class CategoryDeletionTests : IDisposable
{
    private readonly TempDir _dir = new();
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void EmptyCategory_CanBeDeleted_AndStaysDeletedAfterRestart()
    {
        var service = new ProductService(_dir.FullPath, seedDemoData: false);
        Assert.Null(service.AddCategory("Помилкова"));
        int id = Assert.Single(service.GetCategories()).Id;

        Assert.Null(service.DeleteCategory(id));
        Assert.Empty(service.GetCategories());

        var reloaded = new ProductService(_dir.FullPath, seedDemoData: false);
        Assert.Empty(reloaded.GetCategories());
    }

    [Fact]
    public void CategoryWithProducts_CannotBeDeleted()
    {
        var service = new ProductService(_dir.FullPath, seedDemoData: false);
        Assert.Null(service.AddCategory("Електроніка"));
        int categoryId = Assert.Single(service.GetCategories()).Id;
        Assert.Null(service.AddProduct(new Product
        {
            Article = "EL-1", Name = "Миша", Price = 100,
            Quantity = 5, CategoryId = categoryId
        }));

        string? error = service.DeleteCategory(categoryId);
        Assert.NotNull(error);
        Assert.Contains("товари", error!);
        Assert.Single(service.GetCategories());
        Assert.Equal(categoryId, service.FindByArticle("EL-1")!.CategoryId);

        var reloaded = new ProductService(_dir.FullPath, seedDemoData: false);
        Assert.Single(reloaded.GetCategories());
        Assert.Equal("Електроніка", reloaded.FindByArticle("EL-1")!.CategoryName);
    }

    [Fact]
    public void Category_CanBeDeletedAfterMovingItsProducts()
    {
        var service = new ProductService(_dir.FullPath, seedDemoData: false);
        Assert.Null(service.AddCategory("З помилкою"));
        Assert.Null(service.AddCategory("Правильна"));
        var categories = service.GetCategories();
        int wrongId = categories.Single(c => c.Name == "З помилкою").Id;
        int rightId = categories.Single(c => c.Name == "Правильна").Id;
        Assert.Null(service.AddProduct(new Product
        {
            Article = "PR-1", Name = "Товар", Price = 20,
            Quantity = 1, CategoryId = wrongId
        }));

        Assert.NotNull(service.DeleteCategory(wrongId));
        Assert.Null(service.UpdateProduct("PR-1", new Product
        {
            Article = "PR-1", Name = "Товар", Price = 20,
            Quantity = 1, CategoryId = rightId
        }));
        Assert.Null(service.DeleteCategory(wrongId));
        Assert.Single(service.GetCategories());
        Assert.Equal("Правильна", service.FindByArticle("PR-1")!.CategoryName);
    }

    [Fact]
    public void UnknownCategory_ReturnsError()
    {
        var service = new ProductService(_dir.FullPath, seedDemoData: false);
        Assert.NotNull(service.DeleteCategory(999));
    }
}
