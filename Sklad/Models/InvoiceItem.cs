using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json.Serialization;

namespace sklad.Models
{
    // one line of the invoice
    public class InvoiceItem
    {
        public string Article { get; set; } = "";
        public string ProductName { get; set; } = ""; // name at the moment of creating the invoice
        public int Quantity { get; set; }
        public decimal Price { get; set; }

        [JsonIgnore]
        public decimal Total
        {
            get { return Quantity * Price; }
        }
    }
}
