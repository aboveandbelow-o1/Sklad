using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;

namespace sklad.Services
{
    // invoices: create, post, cancel, delete. saved to invoices.json
    // when posting / cancelling it changes stock through ProductService (the same one the catalog uses)
    public class InvoiceService
    {
        public const int MaxItems = 100;
        public const int MaxQuantity = 1000000;
        public const decimal MaxPrice = 10000000;

        JsonStorageService<Invoice> storage;
        List<Invoice> invoices;
        ProductService products;
        CounterpartyService counterparties;
        AccessControlService access;

        public InvoiceService(ProductService products, CounterpartyService counterparties, AccessControlService access, string? dataDirectory = null)
        {
            this.products = products;
            this.counterparties = counterparties;
            this.access = access;
            storage = new JsonStorageService<Invoice>("invoices.json", dataDirectory);
            invoices = storage.LoadData();
        }

        // newest first
        public List<Invoice> GetInvoices()
        {
            List<Invoice> result = new List<Invoice>(invoices);
            result.Sort((a, b) =>
            {
                int compare = b.Date.CompareTo(a.Date);
                if (compare == 0)
                {
                    compare = string.Compare(b.Number, a.Number);
                }
                return compare;
            });
            return result;
        }

        public Invoice? Find(string? number)
        {
            if (number == null)
            {
                return null;
            }
            foreach (var invoice in invoices)
            {
                if (string.Equals(invoice.Number, number.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return invoice;
                }
            }
            return null;
        }

        public bool IsCounterpartyUsed(string code)
        {
            foreach (var invoice in invoices)
            {
                if (string.Equals(invoice.CounterpartyCode, code, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        // filter for the invoices table, null means "any"
        public static bool Matches(Invoice invoice, string? search, InvoiceType? type, InvoiceStatus? status, DateTime? from, DateTime? to)
        {
            if (type != null && invoice.Type != type) return false;
            if (status != null && invoice.Status != status) return false;
            if (from != null && invoice.Date.Date < from.Value.Date) return false;
            if (to != null && invoice.Date.Date > to.Value.Date) return false;

            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }
            string text = search.Trim();
            return invoice.Number.Contains(text, StringComparison.OrdinalIgnoreCase)
                || invoice.CounterpartyName.Contains(text, StringComparison.OrdinalIgnoreCase)
                || invoice.CounterpartyCode.Contains(text, StringComparison.OrdinalIgnoreCase);
        }

        // next free number: ПН-0001, ПН-0002 ... or ВН-0001 ...
        public string GenerateNumber(InvoiceType type)
        {
            string prefix = type == InvoiceType.Incoming ? "ПН-" : "ВН-";
            int max = 0;
            foreach (var invoice in invoices)
            {
                if (invoice.Number.StartsWith(prefix))
                {
                    int number;
                    if (int.TryParse(invoice.Number.Substring(prefix.Length), out number) && number > max)
                    {
                        max = number;
                    }
                }
            }
            return prefix + (max + 1).ToString("D4");
        }

        // creates a draft, if post == true also posts it
        // returns (error, number). error == null means everything is fine
        public (string?, string) Create(Invoice draft, UserSession session, bool post)
        {
            string action = "Створення накладної";
            if (!access.Demand(session, Permission.CreateInvoice, action, "Накладна"))
            {
                return ("Недостатньо прав для створення накладної.", "");
            }
            if (post && !access.Demand(session, Permission.PostInvoice, "Проведення накладної", "Накладна"))
            {
                return ("Недостатньо прав для проведення накладної.", "");
            }

            string? error = Validate(draft);
            if (error == null && post)
            {
                // check stock before saving, so we don't create a useless draft
                error = CheckStock(draft.Type, draft.Items, false);
            }
            if (error != null)
            {
                return (Reject(action, "Нова накладна", error), "");
            }

            Counterparty counterparty = counterparties.Find(draft.CounterpartyCode)!;
            Invoice invoice = new Invoice();
            invoice.Number = GenerateNumber(draft.Type);
            invoice.Date = draft.Date.Date;
            invoice.Type = draft.Type;
            invoice.Status = InvoiceStatus.Draft;
            invoice.CounterpartyCode = counterparty.Code;
            invoice.CounterpartyName = counterparty.Name;
            invoice.Comment = (draft.Comment ?? "").Trim();
            invoice.CreatedBy = session.User.Login;
            invoice.CreatedAt = DateTime.Now;

            foreach (var item in draft.Items)
            {
                // article and name are taken from the catalog (Validate already checked that the product exists)
                Product product = products.FindByArticle(item.Article)!;
                InvoiceItem newItem = new InvoiceItem();
                newItem.Article = product.Article;
                newItem.ProductName = product.Name;
                newItem.Quantity = item.Quantity;
                newItem.Price = item.Price;
                invoice.Items.Add(newItem);
            }

            List<Invoice> newList = new List<Invoice>(invoices);
            newList.Add(invoice);
            storage.SaveData(newList); // file first, then memory
            invoices.Add(invoice);

            AuditLog.Record(action, invoice.Number, "Успішно",
                $"Тип: {invoice.TypeDisplay.ToLower()}; контрагент: {invoice.CounterpartyName}; позицій: {invoice.Items.Count}; сума: {invoice.TotalSum:0.00}");

            if (!post)
            {
                return (null, invoice.Number);
            }

            string? postError = Post(invoice.Number, session);
            if (postError != null)
            {
                return ($"Накладну {invoice.Number} збережено як чернетку, але не проведено: {postError}", invoice.Number);
            }
            return (null, invoice.Number);
        }

        // Draft -> Posted. incoming adds to stock, outgoing takes from it
        public string? Post(string number, UserSession session)
        {
            string action = "Проведення накладної";
            if (!access.Demand(session, Permission.PostInvoice, action, number))
            {
                return "Недостатньо прав для проведення накладної.";
            }

            Invoice? invoice = Find(number);
            if (invoice == null)
            {
                return Reject(action, number, "Накладну не знайдено.");
            }
            if (invoice.Status != InvoiceStatus.Draft)
            {
                return Reject(action, number, $"Провести можна лише чернетку. Поточний стан: {invoice.StatusDisplay}.");
            }

            string? error = CheckStock(invoice.Type, invoice.Items, false);
            if (error != null)
            {
                return Reject(action, number, error);
            }

            int sign = invoice.Type == InvoiceType.Incoming ? 1 : -1;
            error = ApplyStockChanges(invoice, sign, inv =>
            {
                inv.Status = InvoiceStatus.Posted;
                inv.PostedBy = session.User.Login;
                inv.PostedAt = DateTime.Now;
            });
            if (error != null)
            {
                return Reject(action, number, error);
            }

            AuditLog.Record(action, number, "Успішно",
                $"Тип: {invoice.TypeDisplay.ToLower()}; одиниць: {invoice.TotalQuantity}; сума: {invoice.TotalSum:0.00}");
            return null;
        }

        // Posted -> Cancelled. stock goes back to how it was before posting
        public string? Cancel(string number, UserSession session)
        {
            string action = "Скасування накладної";
            if (!access.Demand(session, Permission.CancelInvoice, action, number))
            {
                return "Скасовувати накладні може лише адміністратор.";
            }

            Invoice? invoice = Find(number);
            if (invoice == null)
            {
                return Reject(action, number, "Накладну не знайдено.");
            }
            if (invoice.Status != InvoiceStatus.Posted)
            {
                return Reject(action, number, $"Скасувати можна лише проведену накладну. Поточний стан: {invoice.StatusDisplay}.");
            }

            string? error = CheckStock(invoice.Type, invoice.Items, true);
            if (error != null)
            {
                return Reject(action, number, error);
            }

            int sign = invoice.Type == InvoiceType.Incoming ? -1 : 1; // opposite to posting
            error = ApplyStockChanges(invoice, sign, inv =>
            {
                inv.Status = InvoiceStatus.Cancelled;
                inv.CancelledBy = session.User.Login;
                inv.CancelledAt = DateTime.Now;
            });
            if (error != null)
            {
                return Reject(action, number, error);
            }

            AuditLog.Record(action, number, "Успішно", "Залишки повернуто до стану перед проведенням.");
            return null;
        }

        // only drafts and cancelled invoices can be deleted
        public string? Delete(string number, UserSession session)
        {
            string action = "Видалення накладної";
            if (!access.Demand(session, Permission.DeleteInvoice, action, number))
            {
                return "Видаляти накладні може лише адміністратор.";
            }

            Invoice? invoice = Find(number);
            if (invoice == null)
            {
                return Reject(action, number, "Накладну не знайдено.");
            }
            if (invoice.Status == InvoiceStatus.Posted)
            {
                return Reject(action, number, "Проведену накладну не можна видалити. Спочатку скасуйте її.");
            }

            List<Invoice> newList = new List<Invoice>(invoices);
            newList.Remove(invoice);
            storage.SaveData(newList);
            invoices.Remove(invoice);

            AuditLog.Record(action, number, "Успішно", "Стан: " + invoice.StatusDisplay);
            return null;
        }

        string? Validate(Invoice draft)
        {
            if (counterparties.Find(draft.CounterpartyCode) == null) return "Оберіть контрагента з довідника.";
            if (draft.Date == default(DateTime)) return "Вкажіть дату накладної.";
            if (draft.Date.Date > DateTime.Today) return "Дата накладної не може бути в майбутньому.";
            if ((draft.Comment ?? "").Trim().Length > 200) return "Коментар не може бути довшим за 200 символів.";
            if (draft.Items == null || draft.Items.Count == 0) return "Додайте до накладної хоча б один товар.";
            if (draft.Items.Count > MaxItems) return $"Накладна може містити не більше {MaxItems} позицій.";

            List<string> usedArticles = new List<string>();
            foreach (var item in draft.Items)
            {
                Product? product = products.FindByArticle(item.Article);
                if (product == null) return $"Товар з артикулом «{item.Article}» не знайдено в каталозі.";

                string article = product.Article.ToUpper();
                if (usedArticles.Contains(article)) return $"Товар «{product.Name}» додано до накладної двічі.";
                usedArticles.Add(article);

                if (item.Quantity <= 0) return $"Кількість товару «{product.Name}» має бути більшою за нуль.";
                if (item.Quantity > MaxQuantity) return $"Кількість товару «{product.Name}» завелика.";
                if (item.Price < 0) return $"Ціна товару «{product.Name}» не може бути від'ємною.";
                if (item.Price > MaxPrice) return $"Ціна товару «{product.Name}» завелика.";
            }
            return null;
        }

        // checks if there is enough goods on the warehouse
        // stock goes down when posting outgoing or cancelling incoming
        string? CheckStock(InvoiceType type, List<InvoiceItem> items, bool cancelling)
        {
            bool decreases;
            if (type == InvoiceType.Outgoing)
            {
                decreases = !cancelling;
            }
            else
            {
                decreases = cancelling;
            }

            foreach (var item in items)
            {
                Product? product = products.FindByArticle(item.Article);
                if (product == null)
                {
                    return $"Товар з артикулом «{item.Article}» відсутній у каталозі.";
                }

                if (decreases && product.Quantity < item.Quantity)
                {
                    if (cancelling)
                    {
                        return $"Скасування неможливе: товару «{product.Name}» на складі {product.Quantity} шт., а потрібно повернути {item.Quantity} шт. (частину вже видано).";
                    }
                    return $"Недостатньо товару «{product.Name}»: потрібно {item.Quantity} шт., на складі {product.Quantity} шт.";
                }

                if (!decreases && (long)product.Quantity + item.Quantity > int.MaxValue)
                {
                    return $"Залишок товару «{product.Name}» перевищить допустиме значення.";
                }
            }
            return null;
        }

        // changes stock for every line and saves the new state of the invoice
        // if something fails, already changed stock is returned back (rollback)
        string? ApplyStockChanges(Invoice invoice, int sign, Action<Invoice> changeInvoice)
        {
            List<InvoiceItem> done = new List<InvoiceItem>();
            try
            {
                foreach (var item in invoice.Items)
                {
                    if (!products.ChangeQuantity(item.Article, sign * item.Quantity))
                    {
                        Rollback(done, sign);
                        return $"Не вдалося змінити залишок товару «{item.ProductName}».";
                    }
                    done.Add(item);
                }

                // save a copy with the new state, change the original only if saving worked
                Invoice updated = Clone(invoice);
                changeInvoice(updated);

                List<Invoice> newList = new List<Invoice>();
                foreach (var inv in invoices)
                {
                    newList.Add(inv == invoice ? updated : inv);
                }
                storage.SaveData(newList);

                changeInvoice(invoice);
                return null;
            }
            catch (Exception ex)
            {
                Rollback(done, sign);
                AuditLog.Record("Зміна залишків за накладною", invoice.Number, "Помилка", ex.Message, exception: ex);
                throw;
            }
        }

        void Rollback(List<InvoiceItem> done, int sign)
        {
            // backwards order
            for (int i = done.Count - 1; i >= 0; i--)
            {
                products.ChangeQuantity(done[i].Article, -sign * done[i].Quantity);
            }
        }

        static string Reject(string action, string target, string reason)
        {
            AuditLog.Record(action, target, "Відмовлено", reason);
            return reason;
        }

        static Invoice Clone(Invoice i)
        {
            Invoice copy = new Invoice();
            copy.Number = i.Number;
            copy.Date = i.Date;
            copy.Type = i.Type;
            copy.Status = i.Status;
            copy.CounterpartyCode = i.CounterpartyCode;
            copy.CounterpartyName = i.CounterpartyName;
            copy.Comment = i.Comment;
            copy.CreatedBy = i.CreatedBy;
            copy.CreatedAt = i.CreatedAt;
            copy.PostedBy = i.PostedBy;
            copy.PostedAt = i.PostedAt;
            copy.CancelledBy = i.CancelledBy;
            copy.CancelledAt = i.CancelledAt;

            foreach (var item in i.Items)
            {
                copy.Items.Add(new InvoiceItem { Article = item.Article, ProductName = item.ProductName, Quantity = item.Quantity, Price = item.Price });
            }
            return copy;
        }
    }
}
