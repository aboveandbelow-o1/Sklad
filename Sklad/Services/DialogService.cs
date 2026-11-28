using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using sklad.Models;
using sklad.ViewModels;
using sklad.Views;

namespace sklad.Services
{
    public class DialogService : IDialogService
    {
        public bool ShowCreateInvoice(CreateInvoiceViewModel viewModel)
        {
            CreateInvoiceWindow window = new CreateInvoiceWindow();
            window.DataContext = viewModel;
            if (Application.Current != null && Application.Current.MainWindow != null && Application.Current.MainWindow.IsVisible)
            {
                window.Owner = Application.Current.MainWindow;
            }
            return window.ShowDialog() == true;
        }

        public string? AskSaveFilePath(string defaultFileName, string filter)
        {
            SaveFileDialog dialog = new SaveFileDialog();
            dialog.FileName = defaultFileName;
            dialog.Filter = filter;
            dialog.AddExtension = true;
            dialog.OverwritePrompt = true;

            if (dialog.ShowDialog() == true)
            {
                return dialog.FileName;
            }
            return null;
        }

        public bool PrintReport(ReportData report)
        {
            return ReportPrinter.PrintToPdf(report);
        }

        public void OpenFile(string path)
        {
            // windows chooses the program itself (Word for docx)
            ProcessStartInfo info = new ProcessStartInfo(path);
            info.UseShellExecute = true;
            Process.Start(info);
        }
    }
}
