using System.IO;
using sklad.Models;
using sklad.Services;

namespace sklad.Tests;

public class ProductServiceTests : IDisposable
{
    private readonly TempDir _dir = new();

    public void Dispose() => _dir.Dispose();

    // Сервіс без демонстраційних даних, але з однією категорією (Id = 1).
    private ProductService Create()
    {
        var service = new ProductService(_dir.FullPath, seedDemoData: false);
        if (service.GetCategories().Count == 0)
            service.AddCategory("Електроніка");
        return service;
    }

    private static Product Sample(string article = "EL-001") => new()
    {
        Article = article,
        Name = "Бездротова миша",
        Price = 450m,
        Quantity = 10,
        CategoryId = 1
    };

    [Fact]
    public void AddProduct_ValidProduct_IsAddedWithCategoryName()
    {
        ProductService service = Create();

        Assert.Null(service.AddProduct(Sample()));

        Product? saved = service.FindByArticle("EL-001");
        Assert.NotNull(saved);
        Assert.Equal("Електроніка", saved!.CategoryName);
    }

    [Fact]
    public void AddProduct_DuplicateArticle_ReturnsError_CaseInsensitive()
    {
        ProductService service = Create();
        service.AddProduct(Sample("EL-001"));

        Assert.NotNull(service.AddProduct(Sample("el-001")));
        Assert.Single(service.GetProducts());
    }

    [Fact]
    public void AddProduct_EmptyArticle_ReturnsError()
        => Assert.NotNull(Create().AddProduct(Sample("  ")));

    [Fact]
    public void AddProduct_NegativePrice_ReturnsError()
    {
        Product product = Sample();
        product.Price = -1m;

        Assert.NotNull(Create().AddProduct(product));
    }

    [Fact]
    public void AddProduct_NegativeQuantity_ReturnsError()
    {
        Product product = Sample();
        product.Quantity = -5;

        Assert.NotNull(Create().AddProduct(product));
    }

    [Fact]
    public void AddProduct_UnknownCategory_ReturnsError()
    {
        Product product = Sample();
        product.CategoryId = 999;

        Assert.NotNull(Create().AddProduct(product));
    }

    [Fact]
    public void UpdateProduct_ChangesFields()
    {
        ProductService service = Create();
        service.AddProduct(Sample());

        Product changed = Sample();
        changed.Name = "Миша ігрова";
        changed.Price = 999.99m;

        Assert.Null(service.UpdateProduct("EL-001", changed));
        Product updated = service.FindByArticle("EL-001")!;
        Assert.Equal("Миша ігрова", updated.Name);
        Assert.Equal(999.99m, updated.Price);
    }

    [Fact]
    public void UpdateProduct_ToExistingArticleOfAnotherProduct_ReturnsError()
    {
        ProductService service = Create();
        service.AddProduct(Sample("A-1"));
        service.AddProduct(Sample("A-2"));

        Assert.NotNull(service.UpdateProduct("A-2", Sample("A-1")));
    }

    [Fact]
    public void UpdateProduct_UnknownArticle_ReturnsError()
        => Assert.NotNull(Create().UpdateProduct("NO-SUCH", Sample()));

    [Fact]
    public void DeleteProduct_Existing_ReturnsTrue_AndRemovesIt()
    {
        ProductService service = Create();
        service.AddProduct(Sample());

        Assert.True(service.DeleteProduct("EL-001"));
        Assert.Null(service.FindByArticle("EL-001"));
    }

    [Fact]
    public void DeleteProduct_Missing_ReturnsFalse()
        => Assert.False(Create().DeleteProduct("NO-SUCH"));

    [Fact]
    public void ChangeQuantity_Increase_And_Decrease_Work()
    {
        ProductService service = Create();
        service.AddProduct(Sample());   // 10 шт.

        Assert.True(service.ChangeQuantity("EL-001", +5));
        Assert.True(service.ChangeQuantity("EL-001", -3));

        Assert.Equal(12, service.FindByArticle("EL-001")!.Quantity);
    }

    [Fact]
    public void ChangeQuantity_BelowZero_ReturnsFalse_AndKeepsQuantity()
    {
        ProductService service = Create();
        service.AddProduct(Sample());   // 10 шт.

        Assert.False(service.ChangeQuantity("EL-001", -11));

        Assert.Equal(10, service.FindByArticle("EL-001")!.Quantity);
    }

    [Fact]
    public void AddCategory_Duplicate_ReturnsError()
    {
        ProductService service = Create();

        Assert.NotNull(service.AddCategory("електроніка"));
    }

    [Fact]
    public void AddCategory_AssignsNextId()
    {
        ProductService service = Create();

        Assert.Null(service.AddCategory("Канцтовари"));

        Assert.Equal(new[] { 1, 2 }, service.GetCategories().Select(c => c.Id).OrderBy(i => i));
    }

    [Fact]
    public void Data_IsPersistedBetweenInstances()
    {
        Create().AddProduct(Sample());

        var second = new ProductService(_dir.FullPath, seedDemoData: false);

        Assert.Single(second.GetProducts());
        Assert.Equal("Електроніка", second.GetProducts()[0].CategoryName);
    }

    [Fact]
    public void DemoData_IsCreatedOnFirstRun()
    {
        var service = new ProductService(_dir.FullPath);

        Assert.NotEmpty(service.GetProducts());
        Assert.NotEmpty(service.GetCategories());
    }

    [Theory]
    [InlineData("миша", 0, true)]      // за частиною назви (регістр не важливий)
    [InlineData("МИША", 0, true)]
    [InlineData("el-0", 0, true)]      // за частиною артикулу
    [InlineData("клавіатура", 0, false)]
    [InlineData("", 1, true)]          // порожній пошук + потрібна категорія
    [InlineData("", 2, false)]         // інша категорія
    [InlineData("миша", 2, false)]     // назва підходить, але категорія — ні
    [InlineData(null, 0, true)]
    public void Matches_FiltersByTextAndCategory(string? search, int categoryId, bool expected)
    {
        Product product = Sample();

        Assert.Equal(expected, ProductService.Matches(product, search, categoryId));
    }

    [Fact]
    public void ChangeQuantity_Overflow_IsRejected()
    {
        ProductService service = Create();
        Product product = Sample();
        product.Quantity = int.MaxValue;
        service.AddProduct(product);
        Assert.False(service.ChangeQuantity(product.Article, 1));
        Assert.Equal(int.MaxValue, service.FindByArticle(product.Article)!.Quantity);
    }

    [Fact]
    public void UpdateProduct_CannotChangeArticle()
    {
        ProductService service = Create();
        service.AddProduct(Sample("A-1"));
        Assert.NotNull(service.UpdateProduct("A-1", Sample("A-2")));
        Assert.NotNull(service.FindByArticle("A-1"));
    }

    [Fact]
    public void FailedSave_DoesNotAddProductInMemory()
    {
        ProductService service = Create();
        Directory.CreateDirectory(Path.Combine(_dir.FullPath, "products.json.tmp"));
        Exception error = Record.Exception(() => service.AddProduct(Sample("A-2")))!;
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Null(service.FindByArticle("A-2"));
    }
}
