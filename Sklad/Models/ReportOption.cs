using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace sklad.Models
{
    // item for the "report type" combo box
    public class ReportOption
    {
        public ReportKind Kind { get; set; }
        public string Name { get; set; } = "";
        public bool NeedsPeriod { get; set; }

        public ReportOption(ReportKind kind, string name, bool needsPeriod)
        {
            Kind = kind;
            Name = name;
            NeedsPeriod = needsPeriod;
        }
    }
}
