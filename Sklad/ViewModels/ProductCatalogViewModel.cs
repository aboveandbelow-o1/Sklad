using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Input;
using sklad.Helpers;
using sklad.Models;
using sklad.Services;

namespace sklad.ViewModels;

// Каталог товарів: перегляд, пошук за назвою/артикулом, фільтр за категорією. Адміністратор додатково може додавати, редагувати й видаляти товари та категорії; для комірника каталог доступний лише для читання.
public class ProductCatalogViewModel : ViewModelBase
{
    // «Псевдокатегорія» для фільтра: Id = 0 означає «показувати всі».
    private static readonly Category AllCategories = new() { Id = 0, Name = "Усі категорії" };

    private readonly UserSession _session;
    private readonly ProductService _service;
    private readonly IMessageService _messages;
    private readonly CollectionViewSource _viewSource = new();

    private string _searchText = string.Empty;
    private Category _selectedFilterCategory = AllCategories;
    private Product? _selectedProduct;

    private string _article = string.Empty;
    private string _name = string.Empty;
    private string _priceText = string.Empty;
    private string _quantityText = string.Empty;
    private string _shelfLifeText = string.Empty;
    private string _addedDateText = "Буде встановлено автоматично";
    private Category? _selectedCategory;
    private string _newCategoryName = string.Empty;
    private Category? _categoryToDelete;

    private int _shownCount;
    private string _countText = string.Empty;
    private string _statusText = string.Empty;

    public ProductCatalogViewModel(UserSession session, ProductService service, IMessageService messages)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _messages = messages ?? throw new ArgumentNullException(nameof(messages));

        // Динамічна фільтрація: подія Filter викликається для кожного елемента при Refresh().
        _viewSource.Source = Products;
        _viewSource.Filter += OnFilter;

        SaveCommand = new RelayCommand(() => Save(), () => CanEdit);
        NewCommand = new RelayCommand(() => StartNew(), () => CanEdit);
        DeleteCommand = new RelayCommand(() => Delete(), () => CanEdit && SelectedProduct != null);
        AddCategoryCommand = new RelayCommand(() => AddCategory(), () => CanEdit);
        DeleteCategoryCommand = new RelayCommand(() => DeleteCategory(), () => CanEdit && CategoryToDelete != null);
        ClearFiltersCommand = new RelayCommand(() => ClearFilters());

        LoadCategories();
        LoadProducts();
    }

    // ---------- Колекції ----------

    public ObservableCollection<Product> Products { get; } = new();
    public ObservableCollection<Category> Categories { get; } = new();
    public ObservableCollection<Category> FilterCategories { get; } = new();

    // Подання списку з урахуванням фільтра — саме воно показується в DataGrid.
    public ICollectionView ProductsView => _viewSource.View;

    // ---------- Стан інтерфейсу ----------

    public bool CanEdit => _session.IsAdministrator;

    public bool HasItems => Products.Count > 0;
    public bool IsEmpty => Products.Count == 0;
    public bool NoResults => Products.Count > 0 && _shownCount == 0;

    public bool IsNewMode => SelectedProduct == null;
    public string FormTitle => IsNewMode ? "Новий товар" : "Редагування товару";

    public string CountText
    {
        get => _countText;
        private set => SetProperty(ref _countText, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    // ---------- Пошук і фільтр ----------

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ApplyFilter();
            }
        }
    }

    public Category SelectedFilterCategory
    {
        get => _selectedFilterCategory;
        set
        {
            if (SetProperty(ref _selectedFilterCategory, value ?? AllCategories))
            {
                ApplyFilter();
            }
        }
    }

    // ---------- Вибраний товар ----------

    public Product? SelectedProduct
    {
        get => _selectedProduct;
        set
        {
            if (SetProperty(ref _selectedProduct, value))
            {
                FillForm();
                OnPropertyChanged(nameof(IsNewMode));
                OnPropertyChanged(nameof(FormTitle));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    // ---------- Поля форми ----------

    public string Article
    {
        get => _article;
        set => SetProperty(ref _article, value);
    }

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string PriceText
    {
        get => _priceText;
        set => SetProperty(ref _priceText, value);
    }

    public string QuantityText
    {
        get => _quantityText;
        set => SetProperty(ref _quantityText, value);
    }

    public string ShelfLifeText
    {
        get => _shelfLifeText;
        set => SetProperty(ref _shelfLifeText, value);
    }

    // Поле лише для перегляду: адміністратор не може змінювати дату.
    public string AddedDateText
    {
        get => _addedDateText;
        private set => SetProperty(ref _addedDateText, value);
    }

    public Category? SelectedCategory
    {
        get => _selectedCategory;
        set => SetProperty(ref _selectedCategory, value);
    }

    public string NewCategoryName
    {
        get => _newCategoryName;
        set => SetProperty(ref _newCategoryName, value);
    }

    // Категорія, вибрана тільки для видалення, не змінює форму товару.
    public Category? CategoryToDelete
    {
        get => _categoryToDelete;
        set
        {
            if (SetProperty(ref _categoryToDelete, value))
                CommandManager.InvalidateRequerySuggested();
        }
    }

    // ---------- Команди ----------

    public ICommand SaveCommand { get; }
    public ICommand NewCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand AddCategoryCommand { get; }
    public ICommand DeleteCategoryCommand { get; }
    public ICommand ClearFiltersCommand { get; }

    // ---------- Завантаження даних ----------

    private void LoadCategories()
    {
        int filterId = _selectedFilterCategory.Id;
        int formId = _selectedCategory?.Id ?? -1;
        int deleteId = _categoryToDelete?.Id ?? -1;

        List<Category> categories = _service.GetCategories().OrderBy(c => c.Name).ToList();

        Categories.Clear();
        FilterCategories.Clear();
        FilterCategories.Add(AllCategories);
        foreach (Category category in categories)
        {
            Categories.Add(category);
            FilterCategories.Add(category);
        }

        // Після перебудови списків відновлюємо вибір користувача.
        _selectedFilterCategory = FilterCategories.FirstOrDefault(c => c.Id == filterId) ?? AllCategories;
        _selectedCategory = Categories.FirstOrDefault(c => c.Id == formId);
        _categoryToDelete = Categories.FirstOrDefault(c => c.Id == deleteId);
        OnPropertyChanged(nameof(SelectedFilterCategory));
        OnPropertyChanged(nameof(SelectedCategory));
        OnPropertyChanged(nameof(CategoryToDelete));
        CommandManager.InvalidateRequerySuggested();
    }

    private void LoadProducts()
    {
        SelectedProduct = null;

        Products.Clear();
        foreach (Product product in _service.GetProducts().OrderBy(p => p.Article))
            Products.Add(product);

        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
        ApplyFilter();
    }

    // ---------- Фільтрація ----------

    private void OnFilter(object sender, FilterEventArgs e)
    {
        e.Accepted = e.Item is Product product
                     && ProductService.Matches(product, SearchText, SelectedFilterCategory.Id);
    }

    private void ApplyFilter()
    {
        ProductsView.Refresh();

        _shownCount = ProductsView.Cast<object>().Count();
        CountText = $"Показано: {_shownCount} із {Products.Count}";
        OnPropertyChanged(nameof(NoResults));
    }

    private void ClearFilters()
    {
        SearchText = string.Empty;
        SelectedFilterCategory = AllCategories;
    }

    // ---------- Робота з формою ----------

    private void FillForm()
    {
        if (_selectedProduct == null)
        {
            ClearForm();
            return;
        }

        Article = _selectedProduct.Article;
        Name = _selectedProduct.Name;
        PriceText = _selectedProduct.Price.ToString("0.00", CultureInfo.CurrentCulture);
        QuantityText = _selectedProduct.Quantity.ToString(CultureInfo.CurrentCulture);
        ShelfLifeText = _selectedProduct.ShelfLifeDays?.ToString(CultureInfo.CurrentCulture) ?? string.Empty;
        AddedDateText = _selectedProduct.AddedAt?.ToString("dd.MM.yyyy HH:mm:ss") ?? "Немає даних (старий запис)";
        SelectedCategory = Categories.FirstOrDefault(c => c.Id == _selectedProduct.CategoryId);
    }

    private void ClearForm()
    {
        Article = string.Empty;
        Name = string.Empty;
        PriceText = string.Empty;
        QuantityText = string.Empty;
        ShelfLifeText = string.Empty;
        AddedDateText = "Буде встановлено автоматично";
        SelectedCategory = null;
    }

    private void StartNew()
    {
        if (!EnsureEdit("Відкриття форми товару")) return;
        SelectedProduct = null;
        ClearForm();
        StatusText = string.Empty;
    }

    // Перевірка того, що ввів користувач (формат чисел тощо). Правила предметної області — у ProductService.
    private bool TryReadForm(out Product product, out string error)
    {
        product = new Product();
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(Article))
        {
            error = "Артикул є обов'язковим для заповнення.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            error = "Назва товару є обов'язковою для заповнення.";
            return false;
        }

        // Приймаємо і кому, і крапку як десятковий роздільник.
        string priceText = (PriceText ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(priceText, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out decimal price))
        {
            error = "Ціна має бути числом (наприклад, 125,50).";
            return false;
        }

        if (price < 0)
        {
            error = "Ціна не може бути від'ємною.";
            return false;
        }

        if (!int.TryParse((QuantityText ?? string.Empty).Trim(), NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out int quantity))
        {
            error = "Кількість має бути цілим числом.";
            return false;
        }

        if (quantity < 0)
        {
            error = "Кількість не може бути від'ємною.";
            return false;
        }

        if (SelectedCategory == null)
        {
            error = "Оберіть категорію товару.";
            return false;
        }

        int? shelfLifeDays = null;
        if (!string.IsNullOrWhiteSpace(ShelfLifeText))
        {
            if (!int.TryParse(ShelfLifeText.Trim(), out int days) || days <= 0)
            {
                error = "Термін зберігання має бути додатним цілим числом днів.";
                return false;
            }
            shelfLifeDays = days;
        }

        product = new Product
        {
            ShelfLifeDays = shelfLifeDays,
            Article = Article.Trim(),
            Name = Name.Trim(),
            Price = price,
            Quantity = quantity,
            CategoryId = SelectedCategory.Id
        };
        return true;
    }

    // ---------- Дії ----------

    private void Save()
    {
        if (!EnsureEdit("Збереження товару")) return;

        if (!TryReadForm(out Product product, out string error))
        {
            _messages.ShowError(error);
            return;
        }

        bool isNew = SelectedProduct == null;
        string? serviceError;
        try
        {
            serviceError = isNew ? _service.AddProduct(product)
                : _service.UpdateProduct(SelectedProduct!.Article, product);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AuditLog.Record("Збереження товару", product.Article, "Помилка", ex.Message, exception: ex);
            _messages.ShowError("Помилка збереження: " + ex.Message);
            return;
        }

        if (serviceError != null)
        {
            _messages.ShowError(serviceError);
            return;
        }

        LoadProducts();
        SelectedProduct = Products.FirstOrDefault(p => p.Article == product.Article);
        StatusText = isNew ? $"Товар {product.Article} додано." : $"Зміни товару {product.Article} збережено.";
    }

    private void Delete()
    {
        if (!EnsureEdit("Видалення товару") || SelectedProduct == null) return;

        string article = SelectedProduct.Article;
        string name = SelectedProduct.Name;

        if (!_messages.Confirm($"Видалити товар «{name}» (артикул {article})?"))
        {
            return;
        }

        try
        {
            if (!_service.DeleteProduct(article))
            {
                _messages.ShowError("Товар не знайдено.");
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AuditLog.Record("Видалення товару", article, "Помилка", ex.Message, exception: ex);
            _messages.ShowError("Помилка збереження: " + ex.Message);
            return;
        }
        LoadProducts();
        ClearForm();
        StatusText = $"Товар {article} видалено.";
    }

    private void AddCategory()
    {
        if (!EnsureEdit("Створення категорії")) return;

        string name = NewCategoryName.Trim();
        string? error;
        try { error = _service.AddCategory(name); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AuditLog.Record("Створення категорії", name, "Помилка", ex.Message, exception: ex);
            _messages.ShowError("Помилка збереження: " + ex.Message);
            return;
        }
        if (error != null)
        {
            _messages.ShowError(error);
            return;
        }

        LoadCategories();
        ApplyFilter();
        NewCategoryName = string.Empty;
        StatusText = $"Категорію «{name}» додано.";
    }
    private void DeleteCategory()
    {
        if (!EnsureEdit("Видалення категорії") || CategoryToDelete == null) return;

        int id = CategoryToDelete.Id;
        string name = CategoryToDelete.Name;
        if (!_messages.Confirm($"Видалити категорію «{name}»? Цю дію неможливо скасувати."))
            return;

        string? error;
        try { error = _service.DeleteCategory(id); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AuditLog.Record("Видалення категорії", name, "Помилка", ex.Message, exception: ex);
            _messages.ShowError("Помилка збереження: " + ex.Message);
            return;
        }
        if (error != null)
        {
            _messages.ShowError(error);
            return;
        }

        LoadCategories();
        ApplyFilter();
        CategoryToDelete = null;
        StatusText = $"Категорію «{name}» видалено.";
    }

    private bool EnsureEdit(string action)
    {
        if (CanEdit) return true;
        AuditLog.Record(action, "Каталог", "Відмовлено", "Немає прав адміністратора.");
        _messages.ShowError("Доступ заборонено.");
        return false;
    }
}
