using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace sklad.Models
{
    public enum Permission
    {
        ViewInvoices,
        CreateInvoice,
        PostInvoice,
        CancelInvoice,
        DeleteInvoice,
        ViewCounterparties,
        EditCounterparties,
        ViewReports,
        ExportReports
    }
}
