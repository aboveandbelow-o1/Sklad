using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;
using sklad.Helpers;
using sklad.Models;
using sklad.Services;

namespace sklad.ViewModels
{
    // "Накладні" page: list of invoices, filters, lines of the selected invoice
    // and buttons post / cancel / delete. what is allowed depends on the role
    public class InvoiceManagementViewModel : ViewModelBase
    {
        UserSession session;
        InvoiceService invoices;
        ProductService products;
        CounterpartyService counterparties;
        AccessControlService access;
        IMessageService messages;
        IDialogService dialogs;
        CollectionViewSource viewSource = new CollectionViewSource();

        string searchText = "";
        FilterOption<InvoiceType?> selectedType;
        FilterOption<InvoiceStatus?> selectedStatus;
        DateTime? dateFrom;
        DateTime? dateTo;
        Invoice? selectedInvoice;
        string countText = "";
        string statusText = "";

        public InvoiceManagementViewModel(UserSession session, InvoiceService invoices, ProductService products,
            CounterpartyService counterparties, AccessControlService access, IMessageService messages, IDialogService dialogs)
        {
            this.session = session;
            this.invoices = invoices;
            this.products = products;
            this.counterparties = counterparties;
            this.access = access;
            this.messages = messages;
            this.dialogs = dialogs;

            TypeFilters = new List<FilterOption<InvoiceType?>>();
            TypeFilters.Add(new FilterOption<InvoiceType?>("Усі типи", null));
            TypeFilters.Add(new FilterOption<InvoiceType?>("Прибуткові", InvoiceType.Incoming));
            TypeFilters.Add(new FilterOption<InvoiceType?>("Видаткові", InvoiceType.Outgoing));

            StatusFilters = new List<FilterOption<InvoiceStatus?>>();
            StatusFilters.Add(new FilterOption<InvoiceStatus?>("Усі стани", null));
            StatusFilters.Add(new FilterOption<InvoiceStatus?>("Чернетки", InvoiceStatus.Draft));
            StatusFilters.Add(new FilterOption<InvoiceStatus?>("Проведені", InvoiceStatus.Posted));
            StatusFilters.Add(new FilterOption<InvoiceStatus?>("Скасовані", InvoiceStatus.Cancelled));

            selectedType = TypeFilters[0];
            selectedStatus = StatusFilters[0];

            Invoices = new ObservableCollection<Invoice>();
            SelectedItems = new ObservableCollection<InvoiceItem>();

            // the table shows the view, Filter is called for every invoice on Refresh()
            viewSource.Source = Invoices;
            viewSource.Filter += OnFilter;

            NewIncomingCommand = new RelayCommand(() => CreateInvoice(InvoiceType.Incoming), () => CanCreate);
            NewOutgoingCommand = new RelayCommand(() => CreateInvoice(InvoiceType.Outgoing), () => CanCreate);
            PostCommand = new RelayCommand(PostSelected, () => CanPost && SelectedInvoice != null && SelectedInvoice.Status == InvoiceStatus.Draft);
            CancelInvoiceCommand = new RelayCommand(CancelSelected, () => CanCancel && SelectedInvoice != null && SelectedInvoice.Status == InvoiceStatus.Posted);
            DeleteCommand = new RelayCommand(DeleteSelected, () => CanDelete && SelectedInvoice != null && SelectedInvoice.Status != InvoiceStatus.Posted);
            ClearFiltersCommand = new RelayCommand(ClearFilters);

            LoadInvoices(null);
        }

        public ObservableCollection<Invoice> Invoices { get; }
        public ObservableCollection<InvoiceItem> SelectedItems { get; }
        public List<FilterOption<InvoiceType?>> TypeFilters { get; }
        public List<FilterOption<InvoiceStatus?>> StatusFilters { get; }

        public ICollectionView InvoicesView
        {
            get { return viewSource.View; }
        }

        // rights come from AccessControlService
        public bool CanCreate
        {
            get { return access.HasPermission(session, Permission.CreateInvoice); }
        }

        public bool CanPost
        {
            get { return access.HasPermission(session, Permission.PostInvoice); }
        }

        public bool CanCancel
        {
            get { return access.HasPermission(session, Permission.CancelInvoice); }
        }

        public bool CanDelete
        {
            get { return access.HasPermission(session, Permission.DeleteInvoice); }
        }

        public string RoleHint
        {
            get
            {
                if (CanCancel)
                {
                    return "Адміністратор: доступні створення, проведення, скасування та видалення накладних.";
                }
                return "Комірник: можна створювати та проводити накладні. Скасування й видалення — лише адміністратор.";
            }
        }

        public string SearchText
        {
            get { return searchText; }
            set
            {
                if (SetProperty(ref searchText, value))
                {
                    ApplyFilter();
                }
            }
        }

        public FilterOption<InvoiceType?> SelectedType
        {
            get { return selectedType; }
            set
            {
                if (SetProperty(ref selectedType, value ?? TypeFilters[0]))
                {
                    ApplyFilter();
                }
            }
        }

        public FilterOption<InvoiceStatus?> SelectedStatus
        {
            get { return selectedStatus; }
            set
            {
                if (SetProperty(ref selectedStatus, value ?? StatusFilters[0]))
                {
                    ApplyFilter();
                }
            }
        }

        public DateTime? DateFrom
        {
            get { return dateFrom; }
            set
            {
                if (SetProperty(ref dateFrom, value))
                {
                    ApplyFilter();
                }
            }
        }

        public DateTime? DateTo
        {
            get { return dateTo; }
            set
            {
                if (SetProperty(ref dateTo, value))
                {
                    ApplyFilter();
                }
            }
        }

        public Invoice? SelectedInvoice
        {
            get { return selectedInvoice; }
            set
            {
                if (!SetProperty(ref selectedInvoice, value))
                {
                    return;
                }

                SelectedItems.Clear();
                if (value != null)
                {
                    foreach (var item in value.Items)
                    {
                        SelectedItems.Add(item);
                    }
                }
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(DetailsText));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool HasSelection
        {
            get { return SelectedInvoice != null; }
        }

        // who and when created / posted / cancelled the invoice
        public string DetailsText
        {
            get
            {
                Invoice? i = SelectedInvoice;
                if (i == null)
                {
                    return "Оберіть накладну в таблиці, щоб побачити її склад.";
                }

                string text = $"{i.TypeDisplay} накладна {i.Number} від {i.DateText}; контрагент: {i.CounterpartyName} ({i.CounterpartyCode}).\n";
                text += $"Створив: {i.CreatedBy}, {i.CreatedAt:dd.MM.yyyy HH:mm}.";
                if (i.PostedAt != null)
                {
                    text += $" Провів: {i.PostedBy}, {i.PostedAt:dd.MM.yyyy HH:mm}.";
                }
                if (i.CancelledAt != null)
                {
                    text += $" Скасував: {i.CancelledBy}, {i.CancelledAt:dd.MM.yyyy HH:mm}.";
                }
                if (i.Comment != "")
                {
                    text += "\nКоментар: " + i.Comment;
                }
                return text;
            }
        }

        public string CountText
        {
            get { return countText; }
            set { SetProperty(ref countText, value); }
        }

        public string StatusText
        {
            get { return statusText; }
            set { SetProperty(ref statusText, value); }
        }

        public bool IsEmpty
        {
            get { return Invoices.Count == 0; }
        }

        public ICommand NewIncomingCommand { get; }
        public ICommand NewOutgoingCommand { get; }
        public ICommand PostCommand { get; }
        public ICommand CancelInvoiceCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand ClearFiltersCommand { get; }

        void LoadInvoices(string? selectNumber)
        {
            Invoices.Clear();
            foreach (var invoice in invoices.GetInvoices())
            {
                Invoices.Add(invoice);
            }
            OnPropertyChanged(nameof(IsEmpty));
            ApplyFilter();

            SelectedInvoice = null;
            if (selectNumber != null)
            {
                foreach (var invoice in Invoices)
                {
                    if (invoice.Number == selectNumber)
                    {
                        SelectedInvoice = invoice;
                        break;
                    }
                }
            }
        }

        void OnFilter(object sender, FilterEventArgs e)
        {
            Invoice? invoice = e.Item as Invoice;
            if (invoice == null)
            {
                e.Accepted = false;
                return;
            }
            e.Accepted = InvoiceService.Matches(invoice, SearchText, SelectedType.Value, SelectedStatus.Value, DateFrom, DateTo);
        }

        void ApplyFilter()
        {
            InvoicesView.Refresh();
            int shown = 0;
            foreach (var item in InvoicesView)
            {
                shown++;
            }
            CountText = $"Показано: {shown} із {Invoices.Count}";
        }

        void ClearFilters()
        {
            SearchText = "";
            SelectedType = TypeFilters[0];
            SelectedStatus = StatusFilters[0];
            DateFrom = null;
            DateTo = null;
        }

        void CreateInvoice(InvoiceType type)
        {
            if (!access.Demand(session, Permission.CreateInvoice, "Створення накладної", "Накладна"))
            {
                messages.ShowError("Доступ заборонено.");
                return;
            }
            if (counterparties.GetAll().Count == 0)
            {
                messages.ShowError("Довідник контрагентів порожній. Спочатку адміністратор має додати контрагента.");
                return;
            }
            if (products.GetProducts().Count == 0)
            {
                messages.ShowError("Каталог товарів порожній. Спочатку додайте товари.");
                return;
            }

            CreateInvoiceViewModel viewModel = new CreateInvoiceViewModel(type, session, invoices, products, counterparties, access, messages);
            if (!dialogs.ShowCreateInvoice(viewModel))
            {
                return;
            }

            LoadInvoices(viewModel.CreatedNumber);
            Invoice? created = invoices.Find(viewModel.CreatedNumber);
            if (created != null)
            {
                StatusText = $"Накладну {created.Number} створено ({created.StatusDisplay.ToLower()}).";
            }
        }

        void PostSelected()
        {
            if (SelectedInvoice == null)
            {
                return;
            }
            string number = SelectedInvoice.Number;
            string question;
            if (SelectedInvoice.Type == InvoiceType.Incoming)
            {
                question = $"Провести прибуткову накладну {number}? Залишки товарів збільшаться.";
            }
            else
            {
                question = $"Провести видаткову накладну {number}? Залишки товарів зменшаться.";
            }
            if (!messages.Confirm(question))
            {
                return;
            }

            RunAction(() => invoices.Post(number, session), number, $"Накладну {number} проведено.");
        }

        void CancelSelected()
        {
            if (SelectedInvoice == null)
            {
                return;
            }
            string number = SelectedInvoice.Number;
            if (!messages.Confirm($"Скасувати накладну {number}? Залишки товарів буде повернуто до стану перед проведенням."))
            {
                return;
            }

            RunAction(() => invoices.Cancel(number, session), number, $"Накладну {number} скасовано.");
        }

        void DeleteSelected()
        {
            if (SelectedInvoice == null)
            {
                return;
            }
            string number = SelectedInvoice.Number;
            if (!messages.Confirm($"Видалити накладну {number}? Цю дію неможливо скасувати."))
            {
                return;
            }

            RunAction(() => invoices.Delete(number, session), null, $"Накладну {number} видалено.");
        }

        // same result handling for post / cancel / delete
        // operation is a Func that does the action and returns an error or null
        void RunAction(Func<string?> operation, string? selectAfter, string successText)
        {
            string? error;
            try
            {
                error = operation();
            }
            catch (Exception ex)
            {
                messages.ShowError("Помилка збереження: " + ex.Message);
                return;
            }

            if (error != null)
            {
                messages.ShowError(error);
                return;
            }
            LoadInvoices(selectAfter);
            StatusText = successText;
        }
    }
}
