using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace sklad.Models
{
    // ready report: title, table and totals
    // the same object is shown in the window and saved to docx / pdf
    public class ReportData
    {
        public string Title { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string CreatedBy { get; set; } = "";

        public List<string> Columns { get; set; } = new List<string>();
        public List<double> ColumnWidths { get; set; } = new List<double>(); // relative widths, can be empty
        public List<string[]> Rows { get; set; } = new List<string[]>();
        public List<string> Summary { get; set; } = new List<string>();
    }
}
