using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;
using sklad.ViewModels;

namespace sklad.Services
{
    // windows and dialogs that viewmodels need
    // like IMessageService, it lets us test viewmodels without real windows
    public interface IDialogService
    {
        bool ShowCreateInvoice(CreateInvoiceViewModel viewModel); // true = invoice was created
        string? AskSaveFilePath(string defaultFileName, string filter); // null = user pressed cancel
        bool PrintReport(ReportData report); // true = printing started
        void OpenFile(string path);
    }
}
