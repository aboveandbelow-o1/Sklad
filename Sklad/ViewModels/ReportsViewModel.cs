using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using sklad.Helpers;
using sklad.Models;
using sklad.Services;

namespace sklad.ViewModels
{
    // "Звіти" page: choose report and period, preview, save to word (docx) or pdf
    public class ReportsViewModel : ViewModelBase
    {
        UserSession session;
        ProductService products;
        InvoiceService invoices;
        AccessControlService access;
        IMessageService messages;
        IDialogService dialogs;
        ReportService reports = new ReportService();

        ReportOption selectedOption;
        DateTime? dateFrom = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        DateTime? dateTo = DateTime.Today;
        ReportData? report;
        DataTable? previewTable;
        string statusText = "";

        public ReportsViewModel(UserSession session, ProductService products, InvoiceService invoices,
            AccessControlService access, IMessageService messages, IDialogService dialogs)
        {
            this.session = session;
            this.products = products;
            this.invoices = invoices;
            this.access = access;
            this.messages = messages;
            this.dialogs = dialogs;
            selectedOption = ReportOptions[0];

            BuildCommand = new RelayCommand(Build);
            ExportDocxCommand = new RelayCommand(ExportDocx, () => Report != null && CanExport);
            ExportPdfCommand = new RelayCommand(ExportPdf, () => Report != null && CanExport);
        }

        public List<ReportOption> ReportOptions
        {
            get { return ReportService.Options; }
        }

        public ReportOption SelectedOption
        {
            get { return selectedOption; }
            set
            {
                if (SetProperty(ref selectedOption, value ?? ReportOptions[0]))
                {
                    OnPropertyChanged(nameof(NeedsPeriod));
                    ClearReport();
                }
            }
        }

        public bool NeedsPeriod
        {
            get { return SelectedOption.NeedsPeriod; }
        }

        public bool CanExport
        {
            get { return access.HasPermission(session, Permission.ExportReports); }
        }

        public DateTime? DateFrom
        {
            get { return dateFrom; }
            set { SetProperty(ref dateFrom, value); }
        }

        public DateTime? DateTo
        {
            get { return dateTo; }
            set { SetProperty(ref dateTo, value); }
        }

        public ReportData? Report
        {
            get { return report; }
            set
            {
                if (SetProperty(ref report, value))
                {
                    OnPropertyChanged(nameof(HasReport));
                    OnPropertyChanged(nameof(ReportTitle));
                    OnPropertyChanged(nameof(SummaryText));
                    CommandManager.InvalidateRequerySuggested();
                }
            }
        }

        public bool HasReport
        {
            get { return Report != null; }
        }

        public string ReportTitle
        {
            get { return Report == null ? "" : $"{Report.Title}. {Report.Subtitle}"; }
        }

        public string SummaryText
        {
            get { return Report == null ? "" : string.Join("\n", Report.Summary); }
        }

        // table for the preview DataGrid (columns are created automatically)
        public DataTable? PreviewTable
        {
            get { return previewTable; }
            set { SetProperty(ref previewTable, value); }
        }

        public string StatusText
        {
            get { return statusText; }
            set { SetProperty(ref statusText, value); }
        }

        public ICommand BuildCommand { get; }
        public ICommand ExportDocxCommand { get; }
        public ICommand ExportPdfCommand { get; }

        void Build()
        {
            StatusText = "";
            if (NeedsPeriod)
            {
                string? error = ReportService.ValidatePeriod(DateFrom, DateTo);
                if (error != null)
                {
                    messages.ShowError(error);
                    return;
                }
            }

            string user = session.User.Login;
            List<Product> productList = new List<Product>(products.GetProducts());
            ReportData result;

            switch (SelectedOption.Kind)
            {
                case ReportKind.Inventory:
                    result = reports.BuildInventory(productList, new List<Category>(products.GetCategories()), user);
                    break;
                case ReportKind.Operations:
                    result = reports.BuildOperations(invoices.GetInvoices(), DateFrom!.Value, DateTo!.Value, user);
                    break;
                default:
                    result = reports.BuildMovement(invoices.GetInvoices(), productList, DateFrom!.Value, DateTo!.Value, user);
                    break;
            }

            Report = result;
            PreviewTable = ToDataTable(result);
            StatusText = $"Звіт сформовано: рядків — {result.Rows.Count}.";
        }

        void ExportDocx()
        {
            if (Report == null || !CheckExport("DOCX"))
            {
                return;
            }

            string fileName = Report.Title.Replace(' ', '_') + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".docx";
            string? path = dialogs.AskSaveFilePath(fileName, "Документ Word (*.docx)|*.docx");
            if (path == null)
            {
                return; // user pressed cancel
            }

            try
            {
                DocxReportExporter.Export(Report, path);
            }
            catch (Exception ex)
            {
                AuditLog.Record("Експорт звіту", Report.Title, "Помилка", "Формат: DOCX. " + ex.Message, exception: ex);
                messages.ShowError("Не вдалося зберегти файл: " + ex.Message + "\nМожливо, файл відкрито у Word.");
                return;
            }

            AuditLog.Record("Експорт звіту", Report.Title, "Успішно", "Формат: DOCX; файл: " + Path.GetFileName(path));
            StatusText = "Звіт збережено: " + path;

            if (messages.Confirm("Звіт збережено у Word. Відкрити файл?"))
            {
                try
                {
                    dialogs.OpenFile(path);
                }
                catch (Exception ex)
                {
                    messages.ShowError("Не вдалося відкрити файл: " + ex.Message);
                }
            }
        }

        void ExportPdf()
        {
            if (Report == null || !CheckExport("PDF"))
            {
                return;
            }

            bool printed;
            try
            {
                printed = dialogs.PrintReport(Report);
            }
            catch (Exception ex)
            {
                AuditLog.Record("Експорт звіту", Report.Title, "Помилка", "Формат: PDF. " + ex.Message, exception: ex);
                messages.ShowError("Не вдалося надрукувати звіт: " + ex.Message);
                return;
            }
            if (!printed)
            {
                return; // print dialog was closed
            }

            AuditLog.Record("Експорт звіту", Report.Title, "Успішно", "Формат: PDF (друк через Microsoft Print to PDF)");
            StatusText = "Звіт передано на друк у PDF.";
        }

        bool CheckExport(string format)
        {
            if (access.Demand(session, Permission.ExportReports, "Експорт звіту", format))
            {
                return true;
            }
            messages.ShowError("Доступ заборонено.");
            return false;
        }

        void ClearReport()
        {
            Report = null;
            PreviewTable = null;
            StatusText = "";
        }

        // ReportData -> DataTable
        // symbols . / [ ] ( ) in a column name break DataGrid binding, so they are replaced with spaces
        public static DataTable ToDataTable(ReportData report)
        {
            DataTable table = new DataTable();
            foreach (string column in report.Columns)
            {
                string name = column;
                foreach (char c in "./[]()")
                {
                    name = name.Replace(c, ' ');
                }
                while (table.Columns.Contains(name))
                {
                    name += " ";
                }
                table.Columns.Add(name, typeof(string));
            }

            foreach (string[] row in report.Rows)
            {
                DataRow dataRow = table.NewRow();
                for (int i = 0; i < row.Length && i < table.Columns.Count; i++)
                {
                    dataRow[i] = row[i];
                }
                table.Rows.Add(dataRow);
            }
            return table;
        }
    }
}
