using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;

namespace sklad.Services
{
    // list of counterparties, saved to counterparties.json
    public class CounterpartyService
    {
        JsonStorageService<Counterparty> storage;
        List<Counterparty> items;

        public CounterpartyService(string? dataDirectory = null, bool seedDemoData = true)
        {
            storage = new JsonStorageService<Counterparty>("counterparties.json", dataDirectory);
            bool firstRun = !storage.Exists;
            items = storage.LoadData();

            if (firstRun && seedDemoData)
            {
                AddDemoData();
            }
        }

        // sorted by name
        public List<Counterparty> GetAll()
        {
            List<Counterparty> result = new List<Counterparty>(items);
            result.Sort((a, b) => string.Compare(a.Name, b.Name));
            return result;
        }

        public Counterparty? Find(string? code)
        {
            if (code == null)
            {
                return null;
            }
            foreach (var counterparty in items)
            {
                if (string.Equals(counterparty.Code, code.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return counterparty;
                }
            }
            return null;
        }

        // search by name, code or phone
        public static bool Matches(Counterparty counterparty, string? search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }
            string text = search.Trim();
            return counterparty.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                || counterparty.Code.Contains(text, StringComparison.OrdinalIgnoreCase)
                || counterparty.Phone.Contains(text, StringComparison.OrdinalIgnoreCase);
        }

        public string? Add(Counterparty counterparty)
        {
            string? error = Validate(counterparty, true);
            if (error != null)
            {
                return Reject("Створення контрагента", counterparty.Code, error);
            }

            Counterparty item = Copy(counterparty);
            List<Counterparty> newList = new List<Counterparty>(items);
            newList.Add(item);
            storage.SaveData(newList); // file first, then memory
            items.Add(item);

            AuditLog.Record("Створення контрагента", item.Code, "Успішно", "Назва: " + item.Name);
            return null;
        }

        public string? Update(Counterparty counterparty)
        {
            Counterparty? existing = Find(counterparty.Code);
            if (existing == null)
            {
                return Reject("Редагування контрагента", counterparty.Code, "Контрагента не знайдено.");
            }
            string? error = Validate(counterparty, false);
            if (error != null)
            {
                return Reject("Редагування контрагента", existing.Code, error);
            }

            Counterparty item = Copy(counterparty);
            item.Code = existing.Code; // code can't be changed

            List<Counterparty> newList = new List<Counterparty>();
            foreach (var c in items)
            {
                newList.Add(c == existing ? item : c);
            }
            storage.SaveData(newList);

            string oldName = existing.Name;
            existing.Name = item.Name;
            existing.Phone = item.Phone;
            existing.Address = item.Address;

            AuditLog.Record("Редагування контрагента", existing.Code, "Успішно", $"Було: {oldName}; стало: {existing.Name}");
            return null;
        }

        // isUsed tells if there are invoices with this counterparty
        // (so this class doesn't need InvoiceService)
        public string? Delete(string code, Func<string, bool> isUsed)
        {
            Counterparty? existing = Find(code);
            if (existing == null)
            {
                return Reject("Видалення контрагента", code, "Контрагента не знайдено.");
            }
            if (isUsed(existing.Code))
            {
                return Reject("Видалення контрагента", existing.Code, "Контрагента не можна видалити: на нього посилаються накладні.");
            }

            List<Counterparty> newList = new List<Counterparty>(items);
            newList.Remove(existing);
            storage.SaveData(newList);
            items.Remove(existing);

            AuditLog.Record("Видалення контрагента", existing.Code, "Успішно", "Назва: " + existing.Name);
            return null;
        }

        string? Validate(Counterparty counterparty, bool isNew)
        {
            string code = (counterparty.Code ?? "").Trim();
            string name = (counterparty.Name ?? "").Trim();
            string phone = (counterparty.Phone ?? "").Trim();

            if (code.Length == 0)
            {
                return "Код ЄДРПОУ/ІПН є обов'язковим.";
            }
            if (code.Length != 8 && code.Length != 10)
            {
                return "Код має містити 8 цифр (ЄДРПОУ) або 10 цифр (ІПН).";
            }
            foreach (char c in code)
            {
                if (!char.IsDigit(c))
                {
                    return "Код має містити 8 цифр (ЄДРПОУ) або 10 цифр (ІПН).";
                }
            }

            if (name.Length == 0)
            {
                return "Назва контрагента є обов'язковою.";
            }
            if (name.Length > 100)
            {
                return "Назва не може бути довшою за 100 символів.";
            }

            foreach (char c in phone)
            {
                if (!char.IsDigit(c) && c != '+' && c != '-' && c != '(' && c != ')' && c != ' ')
                {
                    return "Телефон може містити лише цифри, пробіли та символи + - ( ).";
                }
            }

            if (isNew && Find(code) != null)
            {
                return $"Контрагент з кодом {code} уже існує.";
            }
            return null;
        }

        static string Reject(string action, string target, string reason)
        {
            AuditLog.Record(action, target, "Відмовлено", reason);
            return reason;
        }

        static Counterparty Copy(Counterparty c)
        {
            Counterparty copy = new Counterparty();
            copy.Code = (c.Code ?? "").Trim();
            copy.Name = (c.Name ?? "").Trim();
            copy.Phone = (c.Phone ?? "").Trim();
            copy.Address = (c.Address ?? "").Trim();
            return copy;
        }

        void AddDemoData()
        {
            Counterparty c1 = new Counterparty { Code = "32145678", Name = "ТОВ «Техноімпорт»", Phone = "+380 44 123 45 67", Address = "м. Київ, вул. Промислова, 12" };
            Counterparty c2 = new Counterparty { Code = "40987123", Name = "ТОВ «Офіс-Партнер»", Phone = "+380 536 70 11 22", Address = "м. Кременчук, вул. Соборна, 5" };
            Counterparty c3 = new Counterparty { Code = "2894561230", Name = "ФОП Коваленко І. П.", Phone = "+380 67 555 12 34", Address = "м. Полтава, вул. Шевченка, 40" };

            List<Counterparty> demo = new List<Counterparty> { c1, c2, c3 };
            storage.SaveData(demo);
            items.AddRange(demo);
        }
    }
}
