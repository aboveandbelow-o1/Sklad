using sklad.Models;

namespace sklad.Services;

// Пошук, перевірка, зміна й JSON-збереження товарів та категорій.
public class ProductService
{
    private readonly JsonStorageService<Product> _productStorage;
    private readonly JsonStorageService<Category> _categoryStorage;
    private readonly List<Product> _products;
    private readonly List<Category> _categories;

    public ProductService(string? dataDirectory = null, bool seedDemoData = true)
    {
        _productStorage = new JsonStorageService<Product>("products.json", dataDirectory);
        _categoryStorage = new JsonStorageService<Category>("categories.json", dataDirectory);
        bool firstRun = !_productStorage.Exists && !_categoryStorage.Exists;
        _categories = _categoryStorage.LoadData();
        _products = _productStorage.LoadData();
        if (firstRun && seedDemoData) SeedDemoData();
        foreach (Product product in _products) FillCategoryName(product);
    }

    public IReadOnlyList<Product> GetProducts() => _products.ToList();
    public IReadOnlyList<Category> GetCategories() => _categories.ToList();
    public Product? FindByArticle(string article) => _products.FirstOrDefault(p =>
        string.Equals(p.Article, article?.Trim(), StringComparison.OrdinalIgnoreCase));
    public string GetCategoryName(int categoryId) =>
        _categories.FirstOrDefault(c => c.Id == categoryId)?.Name ?? "—";

    public static bool Matches(Product product, string? search, int categoryId)
    {
        if (categoryId != 0 && product.CategoryId != categoryId) return false;
        if (string.IsNullOrWhiteSpace(search)) return true;
        string text = search.Trim();
        return product.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
            || product.Article.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private static string? Reject(string action, string target, string reason)
    {
        AuditLog.Record(action, target, "Відмовлено", reason);
        return reason;
    }

    public string? AddProduct(Product product)
    {
        string? error = Validate(product, null);
        if (error != null) return Reject("Створення товару", product?.Article ?? "-", error);
        Product item = Copy(product);
        // Дату встановлює система під час створення, а не форма користувача.
        item.AddedAt = DateTime.Now;
        FillCategoryName(item);
        List<Product> next = _products.ToList();
        next.Add(item);
        _productStorage.SaveData(next);
        _products.Add(item);
        AuditLog.Record("Створення товару", item.Article, "Успішно",
            $"Назва: {item.Name}; ціна: {item.Price}; кількість: {item.Quantity}; категорія: {item.CategoryId}; термін зберігання: {item.ShelfLifeDays?.ToString() ?? "не задано"}; додано: {item.AddedAt:O}");
        return null;
    }

    public string? UpdateProduct(string oldArticle, Product product)
    {
        Product? existing = FindByArticle(oldArticle);
        if (existing == null) return Reject("Редагування товару", oldArticle, "Не знайдено.");
        if (product == null || !string.Equals(oldArticle.Trim(), (product.Article ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
            return Reject("Редагування товару", oldArticle, "Артикул змінювати не можна: він є ключем для накладних.");
        string? error = Validate(product, oldArticle);
        if (error != null) return Reject("Редагування товару", oldArticle, error);

        Product item = Copy(product);
        // Редагування не змінює початкову дату створення запису.
        item.AddedAt = existing.AddedAt;
        item.Article = existing.Article; // Зберігаємо ключ навіть при різному регістрі введення.
        List<Product> next = _products.Select(p => p == existing ? item : p).ToList();
        _productStorage.SaveData(next);
        AuditLog.Record("Редагування товару", item.Article, "Успішно",
            $"Було: {existing.Name}, {existing.Price}, {existing.Quantity}, термін {existing.ShelfLifeDays?.ToString() ?? "не задано"}; " +
            $"стало: {item.Name}, {item.Price}, {item.Quantity}, термін {item.ShelfLifeDays?.ToString() ?? "не задано"}");
        existing.Name = item.Name;
        existing.Price = item.Price;
        existing.Quantity = item.Quantity;
        existing.CategoryId = item.CategoryId;
        existing.ShelfLifeDays = item.ShelfLifeDays;
        FillCategoryName(existing);
        return null;
    }

    public bool DeleteProduct(string article)
    {
        Product? existing = FindByArticle(article);
        if (existing == null)
        {
            AuditLog.Record("Видалення товару", article, "Відмовлено", "Не знайдено.");
            return false;
        }
        List<Product> next = _products.Where(p => p != existing).ToList();
        _productStorage.SaveData(next);
        _products.Remove(existing);
        AuditLog.Record("Видалення товару", article, "Успішно", "Назва: " + existing.Name);
        return true;
    }

    // Для майбутнього модуля накладних: додатне delta — прихід, від'ємне — видаток.
    public bool ChangeQuantity(string article, int delta)
    {
        Product? product = FindByArticle(article);
        if (product == null)
        {
            AuditLog.Record("Зміна залишку", article, "Відмовлено", "Не знайдено.");
            return false;
        }
        long quantity = (long)product.Quantity + delta;
        if (quantity < 0 || quantity > int.MaxValue)
        {
            AuditLog.Record("Зміна залишку", article, "Відмовлено", "Недостатній залишок або переповнення.");
            return false;
        }

        Product updated = Copy(product);
        updated.Quantity = (int)quantity;
        List<Product> next = _products.Select(p => p == product ? updated : p).ToList();
        _productStorage.SaveData(next);
        int oldQuantity = product.Quantity;
        product.Quantity = updated.Quantity;
        AuditLog.Record("Зміна залишку", article, "Успішно",
            $"Зміна: {delta}; було: {oldQuantity}; стало: {updated.Quantity}");
        return true;
    }

    public string? AddCategory(string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0) return Reject("Створення категорії", name, "Назва порожня.");
        if (_categories.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            return Reject("Створення категорії", name, "Категорія вже існує.");
        int id = _categories.Count == 0 ? 1 : _categories.Max(c => c.Id) + 1;
        Category category = new Category { Id = id, Name = name };
        List<Category> next = _categories.ToList();
        next.Add(category);
        _categoryStorage.SaveData(next);
        _categories.Add(category);
        AuditLog.Record("Створення категорії", name, "Успішно", "ID: " + id);
        return null;
    }

    // Видаляємо лише порожні категорії, щоб товари не втратили зв'язок.
    public string? DeleteCategory(int categoryId)
    {
        Category? category = _categories.FirstOrDefault(c => c.Id == categoryId);
        if (category == null)
            return Reject("Видалення категорії", categoryId.ToString(), "Категорію не знайдено.");

        int count = _products.Count(p => p.CategoryId == categoryId);
        if (count > 0)
            return Reject("Видалення категорії", category.Name,
                $"У цій категорії є товари ({count}). Спочатку перенесіть їх до іншої категорії.");

        List<Category> next = _categories.Where(c => c.Id != categoryId).ToList();
        _categoryStorage.SaveData(next);
        _categories.Remove(category);
        AuditLog.Record("Видалення категорії", category.Name, "Успішно", $"ID: {categoryId}");
        return null;
    }

    private string? Validate(Product product, string? ignoreArticle)
    {
        if (product == null) return "Товар не задано.";
        string article = (product.Article ?? "").Trim();
        if (article.Length == 0) return "Артикул є обов'язковим для заповнення.";
        if (string.IsNullOrWhiteSpace(product.Name)) return "Назва товару є обов'язковою для заповнення.";
        if (product.Price < 0) return "Ціна не може бути від'ємною.";
        if (product.Quantity < 0) return "Кількість не може бути від'ємною.";
        if (product.ShelfLifeDays.HasValue && product.ShelfLifeDays.Value <= 0)
            return "Термін зберігання має бути додатним числом днів.";
        if (!_categories.Any(c => c.Id == product.CategoryId)) return "Оберіть існуючу категорію товару.";
        bool duplicate = _products.Any(p =>
            string.Equals(p.Article, article, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(p.Article, ignoreArticle?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (duplicate) return $"Товар з артикулом «{article}» уже існує.";
        return null;
    }

    private static Product Copy(Product p) => new()
    {
        Article = p.Article.Trim(), Name = p.Name.Trim(), Price = p.Price,
        Quantity = p.Quantity, CategoryId = p.CategoryId,
        AddedAt = p.AddedAt, ShelfLifeDays = p.ShelfLifeDays
    };

    private void FillCategoryName(Product p) => p.CategoryName = GetCategoryName(p.CategoryId);

    private void SeedDemoData()
    {
        Category[] categories =
        {
            new() { Id = 1, Name = "Електроніка" },
            new() { Id = 2, Name = "Побутова техніка" },
            new() { Id = 3, Name = "Канцтовари" },
            new() { Id = 4, Name = "Господарчі товари" }
        };
        Product[] products =
        {
            new() { Article = "EL-001", Name = "Бездротова миша", Price = 450m, Quantity = 25, CategoryId = 1 },
            new() { Article = "EL-002", Name = "Клавіатура механічна", Price = 1890m, Quantity = 12, CategoryId = 1 },
            new() { Article = "EL-003", Name = "USB-накопичувач 64 ГБ", Price = 320m, Quantity = 80, CategoryId = 1 },
            new() { Article = "BT-010", Name = "Електрочайник 1,7 л", Price = 899m, Quantity = 15, CategoryId = 2 },
            new() { Article = "BT-011", Name = "Блендер занурювальний", Price = 1350m, Quantity = 7, CategoryId = 2 },
            new() { Article = "KN-100", Name = "Папір А4 (500 арк.)", Price = 215m, Quantity = 140, CategoryId = 3 },
            new() { Article = "KN-101", Name = "Ручка кулькова синя", Price = 12.5m, Quantity = 600, CategoryId = 3 },
            new() { Article = "GH-200", Name = "Засіб для миття підлоги", Price = 96m, Quantity = 40, CategoryId = 4 }
        };
        // Демонстраційні товари створюються під час першого запуску програми.
        DateTime createdAt = DateTime.Now;
        foreach (Product product in products) product.AddedAt = createdAt;
        _categoryStorage.SaveData(categories);
        _productStorage.SaveData(products);
        _categories.AddRange(categories);
        _products.AddRange(products);
        AuditLog.Record("Перший запуск", "Каталог", "Успішно", "Створено демонстраційні дані.");
    }
}
