using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace sklad.Models
{
    // Draft -> Posted -> Cancelled
    // stock changes only when invoice is posted or cancelled
    public enum InvoiceStatus
    {
        Draft,
        Posted,
        Cancelled
    }
}
