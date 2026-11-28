using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;
using sklad.Services;

namespace sklad.Tests
{
    // common test data: catalog with 2 products, one counterparty and sessions for both roles
    public class WarehouseTestData : IDisposable
    {
        TempDir dir = new TempDir();

        public WarehouseTestData()
        {
            Products = new ProductService(dir.FullPath, seedDemoData: false);
            Products.AddCategory("Електроніка");
            Products.AddProduct(new Product { Article = "EL-001", Name = "Миша", Price = 450m, Quantity = 10, CategoryId = 1 });
            Products.AddProduct(new Product { Article = "EL-002", Name = "Клавіатура", Price = 1200m, Quantity = 5, CategoryId = 1 });

            Counterparties = new CounterpartyService(dir.FullPath, seedDemoData: false);
            Counterparties.Add(new Counterparty { Code = "12345678", Name = "ТОВ «Постачальник»" });

            Access = new AccessControlService();
            Invoices = new InvoiceService(Products, Counterparties, Access, dir.FullPath);

            Admin = new UserSession(new User { Login = "admin", Role = Role.Administrator });
            Storekeeper = new UserSession(new User { Login = "worker", Role = Role.Storekeeper });
        }

        public string DataDirectory
        {
            get { return dir.FullPath; }
        }

        public ProductService Products { get; }
        public CounterpartyService Counterparties { get; }
        public AccessControlService Access { get; }
        public InvoiceService Invoices { get; }
        public UserSession Admin { get; }
        public UserSession Storekeeper { get; }

        public int Stock(string article)
        {
            return Products.FindByArticle(article)!.Quantity;
        }

        // draft with lines (article, quantity), price is always 100
        public static Invoice Draft(InvoiceType type, params (string, int)[] lines)
        {
            Invoice invoice = new Invoice();
            invoice.Type = type;
            invoice.Date = DateTime.Today;
            invoice.CounterpartyCode = "12345678";
            foreach (var line in lines)
            {
                invoice.Items.Add(new InvoiceItem { Article = line.Item1, Quantity = line.Item2, Price = 100m });
            }
            return invoice;
        }

        public void Dispose()
        {
            dir.Dispose();
        }
    }
}
