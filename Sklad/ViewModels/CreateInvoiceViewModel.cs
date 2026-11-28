using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using sklad.Helpers;
using sklad.Models;
using sklad.Services;

namespace sklad.ViewModels
{
    // window for a new invoice: counterparty, date and goods
    // can be saved as a draft or posted right away
    public class CreateInvoiceViewModel : ViewModelBase
    {
        UserSession session;
        InvoiceService invoices;
        AccessControlService access;
        IMessageService messages;

        Counterparty? selectedCounterparty;
        DateTime? date = DateTime.Today;
        string comment = "";
        Product? selectedProduct;
        string quantityText = "1";
        string priceText = "";
        InvoiceItem? selectedItem;
        string errorText = "";

        public CreateInvoiceViewModel(InvoiceType type, UserSession session, InvoiceService invoices, ProductService products,
            CounterpartyService counterparties, AccessControlService access, IMessageService messages)
        {
            Type = type;
            this.session = session;
            this.invoices = invoices;
            this.access = access;
            this.messages = messages;

            Counterparties = new ObservableCollection<Counterparty>(counterparties.GetAll());

            List<Product> productList = new List<Product>(products.GetProducts());
            productList.Sort((a, b) => string.Compare(a.Name, b.Name));
            Products = new ObservableCollection<Product>(productList);

            Items = new ObservableCollection<InvoiceItem>();

            AddItemCommand = new RelayCommand(AddItem, () => SelectedProduct != null);
            RemoveItemCommand = new RelayCommand(RemoveItem, () => SelectedItem != null);
            SaveDraftCommand = new RelayCommand(() => Save(false), () => Items.Count > 0);
            SaveAndPostCommand = new RelayCommand(() => Save(true), () => Items.Count > 0 && CanPost);
            CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(false));
        }

        // the window listens to this event to close itself (true = invoice created)
        public event Action<bool>? CloseRequested;

        public InvoiceType Type { get; }

        public bool IsOutgoing
        {
            get { return Type == InvoiceType.Outgoing; }
        }

        public string WindowTitle
        {
            get { return IsOutgoing ? "Нова видаткова накладна" : "Нова прибуткова накладна"; }
        }

        public string NumberText
        {
            get { return "Номер буде присвоєно: " + invoices.GenerateNumber(Type); }
        }

        public string CounterpartyLabel
        {
            get { return IsOutgoing ? "Покупець (одержувач)" : "Постачальник"; }
        }

        public bool CanPost
        {
            get { return access.HasPermission(session, Permission.PostInvoice); }
        }

        public string CreatedNumber { get; private set; } = "";

        public ObservableCollection<Counterparty> Counterparties { get; }
        public ObservableCollection<Product> Products { get; }
        public ObservableCollection<InvoiceItem> Items { get; }

        public Counterparty? SelectedCounterparty
        {
            get { return selectedCounterparty; }
            set { SetProperty(ref selectedCounterparty, value); }
        }

        public DateTime? Date
        {
            get { return date; }
            set { SetProperty(ref date, value); }
        }

        public string Comment
        {
            get { return comment; }
            set { SetProperty(ref comment, value); }
        }

        public Product? SelectedProduct
        {
            get { return selectedProduct; }
            set
            {
                if (SetProperty(ref selectedProduct, value))
                {
                    // price from the catalog, user can change it
                    PriceText = value == null ? "" : value.Price.ToString("0.00");
                    OnPropertyChanged(nameof(StockText));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public string StockText
        {
            get
            {
                if (SelectedProduct == null)
                {
                    return "";
                }
                return $"На складі: {SelectedProduct.Quantity} шт.";
            }
        }

        public string QuantityText
        {
            get { return quantityText; }
            set { SetProperty(ref quantityText, value); }
        }

        public string PriceText
        {
            get { return priceText; }
            set { SetProperty(ref priceText, value); }
        }

        public InvoiceItem? SelectedItem
        {
            get { return selectedItem; }
            set
            {
                if (SetProperty(ref selectedItem, value))
                {
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public decimal TotalSum
        {
            get
            {
                decimal sum = 0;
                foreach (var item in Items)
                {
                    sum += item.Total;
                }
                return sum;
            }
        }

        public int TotalQuantity
        {
            get
            {
                int count = 0;
                foreach (var item in Items)
                {
                    count += item.Quantity;
                }
                return count;
            }
        }

        public string TotalText
        {
            get { return $"Позицій: {Items.Count}; одиниць: {TotalQuantity}; сума: {ReportService.Money(TotalSum)} грн"; }
        }

        public string ErrorText
        {
            get { return errorText; }
            set
            {
                if (SetProperty(ref errorText, value))
                {
                    OnPropertyChanged(nameof(HasError));
                }
            }
        }

        public bool HasError
        {
            get { return ErrorText != ""; }
        }

        public ICommand AddItemCommand { get; }
        public ICommand RemoveItemCommand { get; }
        public ICommand SaveDraftCommand { get; }
        public ICommand SaveAndPostCommand { get; }
        public ICommand CancelCommand { get; }

        void AddItem()
        {
            ErrorText = "";
            Product? product = SelectedProduct;
            if (product == null)
            {
                ErrorText = "Оберіть товар зі списку.";
                return;
            }

            int quantity;
            if (!InputParser.TryParseQuantity(QuantityText, out quantity) || quantity > InvoiceService.MaxQuantity)
            {
                ErrorText = "Кількість має бути цілим числом більше нуля.";
                return;
            }

            decimal price;
            if (!InputParser.TryParsePrice(PriceText, out price) || price > InvoiceService.MaxPrice)
            {
                ErrorText = "Ціна має бути невід'ємним числом, не більше двох знаків після коми (наприклад, 125,50).";
                return;
            }

            // is this product already in the invoice?
            InvoiceItem? existing = null;
            foreach (var item in Items)
            {
                if (string.Equals(item.Article, product.Article, StringComparison.OrdinalIgnoreCase))
                {
                    existing = item;
                    break;
                }
            }

            if (existing != null && existing.Price != price)
            {
                ErrorText = $"Товар «{product.Name}» уже є в накладній з іншою ціною. Видаліть рядок або вкажіть ту саму ціну.";
                return;
            }

            int newQuantity = quantity;
            if (existing != null)
            {
                newQuantity += existing.Quantity;
            }

            // for outgoing invoice warn right away (the service checks it again)
            if (IsOutgoing && newQuantity > product.Quantity)
            {
                ErrorText = $"Недостатньо товару «{product.Name}»: на складі {product.Quantity} шт., у накладній {newQuantity} шт.";
                return;
            }

            InvoiceItem newItem = new InvoiceItem();
            newItem.Article = product.Article;
            newItem.ProductName = product.Name;
            newItem.Quantity = newQuantity;
            newItem.Price = price;

            if (existing != null)
            {
                // replace the whole row so the DataGrid shows the new quantity
                Items[Items.IndexOf(existing)] = newItem;
            }
            else
            {
                Items.Add(newItem);
            }

            QuantityText = "1";
            RefreshTotals();
        }

        void RemoveItem()
        {
            if (SelectedItem == null)
            {
                return;
            }
            Items.Remove(SelectedItem);
            SelectedItem = null;
            RefreshTotals();
        }

        void Save(bool post)
        {
            ErrorText = "";
            if (SelectedCounterparty == null)
            {
                ErrorText = $"Оберіть контрагента ({CounterpartyLabel.ToLower()}).";
                return;
            }
            if (Date == null)
            {
                ErrorText = "Вкажіть дату накладної.";
                return;
            }
            if (Date.Value.Date > DateTime.Today)
            {
                ErrorText = "Дата накладної не може бути в майбутньому.";
                return;
            }
            if (Items.Count == 0)
            {
                ErrorText = "Додайте до накладної хоча б один товар.";
                return;
            }

            Invoice draft = new Invoice();
            draft.Type = Type;
            draft.Date = Date.Value.Date;
            draft.CounterpartyCode = SelectedCounterparty.Code;
            draft.Comment = Comment;
            foreach (var item in Items)
            {
                draft.Items.Add(item);
            }

            string? error;
            string number;
            try
            {
                (error, number) = invoices.Create(draft, session, post);
            }
            catch (Exception ex)
            {
                AuditLog.Record("Створення накладної", "Нова накладна", "Помилка", ex.Message, exception: ex);
                messages.ShowError("Помилка збереження: " + ex.Message);
                return;
            }

            if (number == "")
            {
                // invoice wasn't created - show why, the form stays as it is
                ErrorText = error ?? "Не вдалося створити накладну.";
                return;
            }

            // invoice was created, but maybe couldn't be posted
            if (error != null)
            {
                messages.ShowError(error);
            }
            CreatedNumber = number;
            CloseRequested?.Invoke(true);
        }

        void RefreshTotals()
        {
            OnPropertyChanged(nameof(TotalSum));
            OnPropertyChanged(nameof(TotalQuantity));
            OnPropertyChanged(nameof(TotalText));
            CommandManager.InvalidateRequerySuggested();
        }
    }
}
