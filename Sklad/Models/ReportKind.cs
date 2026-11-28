using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace sklad.Models
{
    public enum ReportKind
    {
        Inventory,  // current stock
        Operations, // list of invoices for a period
        Movement    // incoming / outgoing per product for a period
    }
}
