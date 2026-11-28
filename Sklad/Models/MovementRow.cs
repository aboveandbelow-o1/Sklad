using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace sklad.Models
{
    // one row of the "movement" report
    public class MovementRow
    {
        public string Article { get; set; } = "";
        public string Name { get; set; } = "";
        public int Incoming { get; set; }
        public int Outgoing { get; set; }
        public int? Stock { get; set; } // null if product was deleted from catalog
    }
}
