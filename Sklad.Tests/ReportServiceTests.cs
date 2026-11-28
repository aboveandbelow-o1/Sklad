using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;
using sklad.Services;

namespace sklad.Tests
{
    public class ReportServiceTests : IDisposable
    {
        WarehouseTestData data = new WarehouseTestData();
        ReportService reports = new ReportService();

        public void Dispose()
        {
            data.Dispose();
        }

        void PostInvoice(InvoiceType type, string article, int quantity)
        {
            data.Invoices.Create(WarehouseTestData.Draft(type, (article, quantity)), data.Admin, true);
        }

        [Fact]
        public void Inventory_ContainsAllProductsAndTotalValue()
        {
            ReportData report = reports.BuildInventory(new List<Product>(data.Products.GetProducts()), new List<Category>(data.Products.GetCategories()), "admin");

            Assert.Equal(2, report.Rows.Count);
            Assert.Equal(report.Columns.Count, report.Rows[0].Length);
            // 10 * 450 + 5 * 1200 = 10 500,00
            Assert.Contains(report.Summary, line => line.Contains(ReportService.Money(10500m)));
        }

        [Fact]
        public void Operations_CountsOnlyPostedInvoicesInTotals()
        {
            PostInvoice(InvoiceType.Incoming, "EL-001", 2);   // 2 * 100 = 200
            data.Invoices.Create(WarehouseTestData.Draft(InvoiceType.Incoming, ("EL-002", 9)), data.Admin, false);

            ReportData report = reports.BuildOperations(data.Invoices.GetInvoices(), DateTime.Today, DateTime.Today, "admin");

            Assert.Equal(2, report.Rows.Count);
            Assert.Contains(report.Summary, line => line.Contains("прибутковими") && line.Contains(ReportService.Money(200m)));
        }

        [Fact]
        public void Operations_PeriodWithoutInvoices_IsEmpty()
        {
            PostInvoice(InvoiceType.Incoming, "EL-001", 2);
            DateTime lastYear = DateTime.Today.AddYears(-1);

            Assert.Empty(reports.BuildOperations(data.Invoices.GetInvoices(), lastYear, lastYear, "admin").Rows);
        }

        [Fact]
        public void Movement_SumsIncomingAndOutgoingPerProduct()
        {
            PostInvoice(InvoiceType.Incoming, "EL-001", 7);
            PostInvoice(InvoiceType.Outgoing, "EL-001", 3);

            ReportData report = reports.BuildMovement(data.Invoices.GetInvoices(), new List<Product>(data.Products.GetProducts()),
                DateTime.Today, DateTime.Today, "admin");

            string[] row = Assert.Single(report.Rows);
            Assert.Equal("EL-001", row[1]);
            Assert.Equal("7", row[3]);   // incoming
            Assert.Equal("3", row[4]);   // outgoing
            Assert.Equal("14", row[6]);  // current stock 10 + 7 - 3
        }

        [Fact]
        public void ValidatePeriod_FromAfterTo_ReturnsError()
        {
            Assert.NotNull(ReportService.ValidatePeriod(DateTime.Today, DateTime.Today.AddDays(-1)));
            Assert.NotNull(ReportService.ValidatePeriod(null, DateTime.Today));
            Assert.Null(ReportService.ValidatePeriod(DateTime.Today, DateTime.Today));
        }

        [Fact]
        public void DocxExport_CreatesValidZipWithDocumentXml()
        {
            ReportData report = reports.BuildInventory(new List<Product>(data.Products.GetProducts()), new List<Category>(data.Products.GetCategories()), "admin");
            string path = Path.Combine(data.DataDirectory, "report.docx");

            DocxReportExporter.Export(report, path);

            using ZipArchive zip = ZipFile.OpenRead(path);
            Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
            Assert.NotNull(zip.GetEntry("_rels/.rels"));
            ZipArchiveEntry document = zip.GetEntry("word/document.xml")!;
            using var reader = new StreamReader(document.Open());
            string xml = reader.ReadToEnd();
            Assert.Contains("Інвентарна відомість", xml);
            Assert.Contains("Клавіатура", xml);
        }

        [Fact]
        public void DocxExport_EscapesSpecialXmlCharacters()
        {
            var report = new ReportData { Title = "Тест <&>", Columns = { "A" }, Rows = { new[] { "ТОВ \"Рога & копита\"" } } };

            string xml = DocxReportExporter.BuildDocumentXml(report);

            Assert.Contains("Тест &lt;&amp;&gt;", xml);
            Assert.DoesNotContain("Рога & копита", xml);
            // result must be valid xml
            System.Xml.Linq.XDocument.Parse(xml);
        }
    }
}
