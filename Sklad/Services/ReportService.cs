using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;

namespace sklad.Services
{
    // makes reports. only counts data, knows nothing about docx, pdf or windows
    public class ReportService
    {
        public static List<ReportOption> Options { get; } = new List<ReportOption>
        {
            new ReportOption(ReportKind.Inventory, "Інвентарна відомість (поточні залишки)", false),
            new ReportOption(ReportKind.Operations, "Журнал накладних за період", true),
            new ReportOption(ReportKind.Movement, "Рух товарів за період (прихід / видаток)", true)
        };

        public static string Money(decimal value)
        {
            return value.ToString("N2", new CultureInfo("uk-UA"));
        }

        public static string? ValidatePeriod(DateTime? from, DateTime? to)
        {
            if (from == null || to == null)
            {
                return "Вкажіть початкову та кінцеву дати періоду.";
            }
            if (from.Value.Date > to.Value.Date)
            {
                return "Початкова дата не може бути пізнішою за кінцеву.";
            }
            return null;
        }

        // current stock of all products
        public ReportData BuildInventory(List<Product> products, List<Category> categories, string userName)
        {
            Dictionary<int, string> categoryNames = new Dictionary<int, string>();
            foreach (var category in categories)
            {
                categoryNames[category.Id] = category.Name;
            }

            List<Product> items = new List<Product>(products);
            items.Sort((a, b) =>
            {
                int compare = string.Compare(GetCategory(categoryNames, a.CategoryId), GetCategory(categoryNames, b.CategoryId));
                if (compare == 0)
                {
                    compare = string.Compare(a.Name, b.Name);
                }
                return compare;
            });

            ReportData report = new ReportData();
            report.Title = "Інвентарна відомість";
            report.Subtitle = $"Залишки товарів станом на {DateTime.Now:dd.MM.yyyy HH:mm}";
            report.CreatedBy = userName;
            report.Columns.AddRange(new string[] { "№", "Артикул", "Назва товару", "Категорія", "Кількість, шт", "Ціна, грн", "Сума, грн" });
            report.ColumnWidths.AddRange(new double[] { 0.6, 1.3, 3.2, 2, 1.3, 1.4, 1.6 });

            long totalUnits = 0;
            decimal totalValue = 0;
            int emptyCount = 0;

            for (int i = 0; i < items.Count; i++)
            {
                Product p = items[i];
                report.Rows.Add(new string[]
                {
                    (i + 1).ToString(), p.Article, p.Name, GetCategory(categoryNames, p.CategoryId),
                    p.Quantity.ToString(), Money(p.Price), Money(p.Price * p.Quantity)
                });

                totalUnits += p.Quantity;
                totalValue += p.Price * p.Quantity;
                if (p.Quantity == 0)
                {
                    emptyCount++;
                }
            }

            report.Summary.Add($"Найменувань товарів: {items.Count}");
            report.Summary.Add($"Загальна кількість одиниць: {totalUnits}");
            report.Summary.Add($"Немає в наявності: {emptyCount} найменувань");
            report.Summary.Add($"Загальна вартість залишків: {Money(totalValue)} грн");
            return report;
        }

        // all invoices for the period
        public ReportData BuildOperations(List<Invoice> invoices, DateTime from, DateTime to, string userName)
        {
            List<Invoice> list = new List<Invoice>();
            foreach (var invoice in invoices)
            {
                if (invoice.Date.Date >= from.Date && invoice.Date.Date <= to.Date)
                {
                    list.Add(invoice);
                }
            }
            list.Sort((a, b) =>
            {
                int compare = a.Date.CompareTo(b.Date);
                if (compare == 0)
                {
                    compare = string.Compare(a.Number, b.Number);
                }
                return compare;
            });

            ReportData report = new ReportData();
            report.Title = "Журнал складських накладних";
            report.Subtitle = $"Період: {from:dd.MM.yyyy} – {to:dd.MM.yyyy}";
            report.CreatedBy = userName;
            report.Columns.AddRange(new string[] { "№", "Номер", "Дата", "Тип", "Контрагент", "Стан", "Кількість, шт", "Сума, грн" });
            report.ColumnWidths.AddRange(new double[] { 0.6, 1.3, 1.3, 1.4, 3, 1.4, 1.3, 1.6 });

            int posted = 0;
            int drafts = 0;
            int cancelled = 0;
            decimal incomingSum = 0;
            decimal outgoingSum = 0;

            for (int i = 0; i < list.Count; i++)
            {
                Invoice inv = list[i];
                report.Rows.Add(new string[]
                {
                    (i + 1).ToString(), inv.Number, inv.DateText, inv.TypeDisplay, inv.CounterpartyName,
                    inv.StatusDisplay, inv.TotalQuantity.ToString(), Money(inv.TotalSum)
                });

                // totals only for posted invoices, because only they changed the stock
                if (inv.Status == InvoiceStatus.Posted)
                {
                    posted++;
                    if (inv.Type == InvoiceType.Incoming)
                    {
                        incomingSum += inv.TotalSum;
                    }
                    else
                    {
                        outgoingSum += inv.TotalSum;
                    }
                }
                else if (inv.Status == InvoiceStatus.Draft)
                {
                    drafts++;
                }
                else
                {
                    cancelled++;
                }
            }

            report.Summary.Add($"Усього документів: {list.Count} (проведено: {posted}, чернеток: {drafts}, скасовано: {cancelled})");
            report.Summary.Add($"Надійшло за проведеними прибутковими накладними: {Money(incomingSum)} грн");
            report.Summary.Add($"Відвантажено за проведеними видатковими накладними: {Money(outgoingSum)} грн");
            return report;
        }

        // how much of each product came in and went out during the period
        public ReportData BuildMovement(List<Invoice> invoices, List<Product> products, DateTime from, DateTime to, string userName)
        {
            Dictionary<string, MovementRow> rows = new Dictionary<string, MovementRow>();

            foreach (var invoice in invoices)
            {
                if (invoice.Status != InvoiceStatus.Posted) continue;
                if (invoice.Date.Date < from.Date || invoice.Date.Date > to.Date) continue;

                foreach (var item in invoice.Items)
                {
                    string key = item.Article.ToUpper();
                    if (!rows.ContainsKey(key))
                    {
                        MovementRow newRow = new MovementRow();
                        newRow.Article = item.Article;
                        newRow.Name = item.ProductName;
                        rows[key] = newRow;
                    }

                    if (invoice.Type == InvoiceType.Incoming)
                    {
                        rows[key].Incoming += item.Quantity;
                    }
                    else
                    {
                        rows[key].Outgoing += item.Quantity;
                    }
                }
            }

            // current name and stock from the catalog
            List<MovementRow> movement = new List<MovementRow>(rows.Values);
            foreach (var row in movement)
            {
                foreach (var product in products)
                {
                    if (string.Equals(product.Article, row.Article, StringComparison.OrdinalIgnoreCase))
                    {
                        row.Name = product.Name;
                        row.Stock = product.Quantity;
                        break;
                    }
                }
            }
            movement.Sort((a, b) => string.Compare(a.Name, b.Name));

            ReportData report = new ReportData();
            report.Title = "Рух товарів";
            report.Subtitle = $"Період: {from:dd.MM.yyyy} – {to:dd.MM.yyyy} (лише проведені накладні)";
            report.CreatedBy = userName;
            report.Columns.AddRange(new string[] { "№", "Артикул", "Назва товару", "Прихід, шт", "Видаток, шт", "Різниця, шт", "Залишок зараз, шт" });
            report.ColumnWidths.AddRange(new double[] { 0.6, 1.3, 3.4, 1.3, 1.3, 1.3, 1.6 });

            long totalIn = 0;
            long totalOut = 0;
            for (int i = 0; i < movement.Count; i++)
            {
                MovementRow m = movement[i];
                int difference = m.Incoming - m.Outgoing;
                string differenceText = difference > 0 ? "+" + difference : difference.ToString();
                string stockText = m.Stock == null ? "видалено" : m.Stock.ToString()!;

                report.Rows.Add(new string[]
                {
                    (i + 1).ToString(), m.Article, m.Name, m.Incoming.ToString(), m.Outgoing.ToString(), differenceText, stockText
                });
                totalIn += m.Incoming;
                totalOut += m.Outgoing;
            }

            report.Summary.Add($"Товарів з рухом: {movement.Count}");
            report.Summary.Add($"Усього надійшло: {totalIn} шт.");
            report.Summary.Add($"Усього видано: {totalOut} шт.");
            return report;
        }

        static string GetCategory(Dictionary<int, string> names, int id)
        {
            if (names.ContainsKey(id))
            {
                return names[id];
            }
            return "—";
        }
    }
}
