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
    // list of counterparties. everyone can look, only admin can change
    public class CounterpartyViewModel : ViewModelBase
    {
        UserSession session;
        CounterpartyService service;
        InvoiceService invoices;
        AccessControlService access;
        IMessageService messages;
        CollectionViewSource viewSource = new CollectionViewSource();

        string searchText = "";
        Counterparty? selected;
        string code = "";
        string name = "";
        string phone = "";
        string address = "";
        string statusText = "";
        string countText = "";

        public CounterpartyViewModel(UserSession session, CounterpartyService service, InvoiceService invoices,
            AccessControlService access, IMessageService messages)
        {
            this.session = session;
            this.service = service;
            this.invoices = invoices;
            this.access = access;
            this.messages = messages;

            Items = new ObservableCollection<Counterparty>();
            viewSource.Source = Items;
            viewSource.Filter += OnFilter;

            NewCommand = new RelayCommand(StartNew, () => CanEdit);
            SaveCommand = new RelayCommand(Save, () => CanEdit);
            DeleteCommand = new RelayCommand(Delete, () => CanEdit && Selected != null);

            Load(null);
        }

        public ObservableCollection<Counterparty> Items { get; }

        public ICollectionView ItemsView
        {
            get { return viewSource.View; }
        }

        public bool CanEdit
        {
            get { return access.HasPermission(session, Permission.EditCounterparties); }
        }

        public bool IsNewMode
        {
            get { return Selected == null; }
        }

        public string FormTitle
        {
            get { return IsNewMode ? "Новий контрагент" : "Редагування контрагента"; }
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

        public Counterparty? Selected
        {
            get { return selected; }
            set
            {
                if (!SetProperty(ref selected, value))
                {
                    return;
                }
                FillForm();
                OnPropertyChanged(nameof(IsNewMode));
                OnPropertyChanged(nameof(FormTitle));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public string Code
        {
            get { return code; }
            set { SetProperty(ref code, value); }
        }

        public string Name
        {
            get { return name; }
            set { SetProperty(ref name, value); }
        }

        public string Phone
        {
            get { return phone; }
            set { SetProperty(ref phone, value); }
        }

        public string Address
        {
            get { return address; }
            set { SetProperty(ref address, value); }
        }

        public string StatusText
        {
            get { return statusText; }
            set { SetProperty(ref statusText, value); }
        }

        public string CountText
        {
            get { return countText; }
            set { SetProperty(ref countText, value); }
        }

        public ICommand NewCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand DeleteCommand { get; }

        void Load(string? selectCode)
        {
            Items.Clear();
            foreach (var c in service.GetAll())
            {
                Items.Add(c);
            }
            ApplyFilter();

            Selected = null;
            if (selectCode != null)
            {
                foreach (var c in Items)
                {
                    if (c.Code == selectCode)
                    {
                        Selected = c;
                        break;
                    }
                }
            }
        }

        void OnFilter(object sender, FilterEventArgs e)
        {
            Counterparty? c = e.Item as Counterparty;
            e.Accepted = c != null && CounterpartyService.Matches(c, SearchText);
        }

        void ApplyFilter()
        {
            ItemsView.Refresh();
            int shown = 0;
            foreach (var item in ItemsView)
            {
                shown++;
            }
            CountText = $"Показано: {shown} із {Items.Count}";
        }

        void FillForm()
        {
            if (selected == null)
            {
                Code = "";
                Name = "";
                Phone = "";
                Address = "";
                return;
            }
            Code = selected.Code;
            Name = selected.Name;
            Phone = selected.Phone;
            Address = selected.Address;
        }

        void StartNew()
        {
            Selected = null;
            FillForm();
            StatusText = "";
        }

        void Save()
        {
            if (!access.Demand(session, Permission.EditCounterparties, "Збереження контрагента", Code))
            {
                messages.ShowError("Доступ заборонено.");
                return;
            }

            Counterparty counterparty = new Counterparty();
            counterparty.Code = Code;
            counterparty.Name = Name;
            counterparty.Phone = Phone;
            counterparty.Address = Address;
            bool isNew = Selected == null;

            string? error;
            try
            {
                if (isNew)
                {
                    error = service.Add(counterparty);
                }
                else
                {
                    error = service.Update(counterparty);
                }
            }
            catch (Exception ex)
            {
                AuditLog.Record("Збереження контрагента", Code, "Помилка", ex.Message, exception: ex);
                messages.ShowError("Помилка збереження: " + ex.Message);
                return;
            }

            if (error != null)
            {
                messages.ShowError(error);
                return;
            }

            string savedCode = Code.Trim();
            Load(savedCode);
            StatusText = isNew ? $"Контрагента {savedCode} додано." : $"Зміни контрагента {savedCode} збережено.";
        }

        void Delete()
        {
            if (Selected == null)
            {
                return;
            }
            if (!access.Demand(session, Permission.EditCounterparties, "Видалення контрагента", Selected.Code))
            {
                messages.ShowError("Доступ заборонено.");
                return;
            }

            string deleteCode = Selected.Code;
            if (!messages.Confirm($"Видалити контрагента «{Selected.Name}» ({deleteCode})?"))
            {
                return;
            }

            string? error;
            try
            {
                // the lambda is passed as Func<string, bool>
                error = service.Delete(deleteCode, c => invoices.IsCounterpartyUsed(c));
            }
            catch (Exception ex)
            {
                AuditLog.Record("Видалення контрагента", deleteCode, "Помилка", ex.Message, exception: ex);
                messages.ShowError("Помилка збереження: " + ex.Message);
                return;
            }

            if (error != null)
            {
                messages.ShowError(error);
                return;
            }
            Load(null);
            StatusText = $"Контрагента {deleteCode} видалено.";
        }
    }
}
