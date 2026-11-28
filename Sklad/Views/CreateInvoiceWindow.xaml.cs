using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using sklad.ViewModels;

namespace sklad.Views
{
    // the window only shows the viewmodel
    // code here is needed only to close the window when the viewmodel says so (CloseRequested)
    public partial class CreateInvoiceWindow : Window
    {
        public CreateInvoiceWindow()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
        }

        void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            CreateInvoiceViewModel? oldViewModel = e.OldValue as CreateInvoiceViewModel;
            if (oldViewModel != null)
            {
                oldViewModel.CloseRequested -= OnCloseRequested;
            }

            CreateInvoiceViewModel? newViewModel = e.NewValue as CreateInvoiceViewModel;
            if (newViewModel != null)
            {
                newViewModel.CloseRequested += OnCloseRequested;
            }
        }

        // setting DialogResult closes the window, ShowDialog() returns this value
        void OnCloseRequested(bool created)
        {
            DialogResult = created;
        }
    }
}
