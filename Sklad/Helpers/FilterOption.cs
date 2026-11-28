using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace sklad.Helpers
{
    // item for a filter combo box: text for the user + value for the program
    // T can be InvoiceType? or InvoiceStatus?
    public class FilterOption<T>
    {
        public string Name { get; set; }
        public T Value { get; set; }

        public FilterOption(string name, T value)
        {
            Name = name;
            Value = value;
        }
    }
}
