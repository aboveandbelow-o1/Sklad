using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json.Serialization;

namespace sklad.Models
{
    public class Invoice
    {
        public string Number { get; set; } = ""; // PN-0001 or VN-0001
        public DateTime Date { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public InvoiceType Type { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;

        public string CounterpartyCode { get; set; } = "";
        public string CounterpartyName { get; set; } = "";
        public string Comment { get; set; } = "";
        public List<InvoiceItem> Items { get; set; } = new List<InvoiceItem>();

        // who and when did something with the invoice
        public string CreatedBy { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public string PostedBy { get; set; } = "";
        public DateTime? PostedAt { get; set; }
        public string CancelledBy { get; set; } = "";
        public DateTime? CancelledAt { get; set; }

        // everything below is only for showing in the window

        [JsonIgnore]
        public decimal TotalSum
        {
            get
            {
                decimal sum = 0;
                foreach (var item in Items)
                {
                    sum += item.Total;
                }
                return sum;
            }
        }

        [JsonIgnore]
        public int TotalQuantity
        {
            get
            {
                int count = 0;
                foreach (var item in Items)
                {
                    count += item.Quantity;
                }
                return count;
            }
        }

        [JsonIgnore]
        public string TypeDisplay
        {
            get { return GetTypeName(Type); }
        }

        [JsonIgnore]
        public string StatusDisplay
        {
            get { return GetStatusName(Status); }
        }

        [JsonIgnore]
        public string DateText
        {
            get { return Date.ToString("dd.MM.yyyy"); }
        }

        public static string GetTypeName(InvoiceType type)
        {
            if (type == InvoiceType.Incoming)
            {
                return "Прибуткова";
            }
            return "Видаткова";
        }

        public static string GetStatusName(InvoiceStatus status)
        {
            switch (status)
            {
                case InvoiceStatus.Draft:
                    return "Чернетка";
                case InvoiceStatus.Posted:
                    return "Проведена";
                default:
                    return "Скасована";
            }
        }
    }
}
