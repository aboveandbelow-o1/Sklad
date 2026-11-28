using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json.Serialization;

namespace sklad.Models
{
    // supplier or buyer
    public class Counterparty
    {
        public string Code { get; set; } = ""; // EDRPOU (8 digits) or IPN (10 digits)
        public string Name { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Address { get; set; } = "";

        // for combo boxes, not saved to json
        [JsonIgnore]
        public string DisplayName
        {
            get { return $"{Name} ({Code})"; }
        }
    }
}
