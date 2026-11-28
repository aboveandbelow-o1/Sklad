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
    public class InvoiceServiceTests : IDisposable
    {
        WarehouseTestData data = new WarehouseTestData();

        public void Dispose()
        {
            data.Dispose();
        }

        string CreateDraft(InvoiceType type, params (string, int)[] lines)
        {
            (string? error, string number) = data.Invoices.Create(WarehouseTestData.Draft(type, lines), data.Storekeeper, false);
            Assert.Null(error);
            return number;
        }

        // create

        [Fact]
        public void Create_Draft_DoesNotChangeStock()
        {
            string number = CreateDraft(InvoiceType.Incoming, ("EL-001", 5));

            Assert.Equal("ПН-0001", number);
            Assert.Equal(InvoiceStatus.Draft, data.Invoices.Find(number)!.Status);
            Assert.Equal(10, data.Stock("EL-001"));
        }

        [Fact]
        public void Create_NumbersAreSequentialPerType()
        {
            Assert.Equal("ПН-0001", CreateDraft(InvoiceType.Incoming, ("EL-001", 1)));
            Assert.Equal("ПН-0002", CreateDraft(InvoiceType.Incoming, ("EL-001", 1)));
            Assert.Equal("ВН-0001", CreateDraft(InvoiceType.Outgoing, ("EL-001", 1)));
        }

        [Fact]
        public void Create_SavesProductNameAndCounterpartyName()
        {
            Invoice invoice = data.Invoices.Find(CreateDraft(InvoiceType.Incoming, ("el-002", 2)))!;

            Assert.Equal("EL-002", invoice.Items[0].Article);
            Assert.Equal("Клавіатура", invoice.Items[0].ProductName);
            Assert.Equal("ТОВ «Постачальник»", invoice.CounterpartyName);
            Assert.Equal("worker", invoice.CreatedBy);
        }

        [Fact]
        public void Create_IsLoadedAgainFromJson()
        {
            string number = CreateDraft(InvoiceType.Incoming, ("EL-001", 3));

            var reloaded = new InvoiceService(data.Products, data.Counterparties, data.Access, data.DataDirectory);
            Invoice? invoice = reloaded.Find(number);
            Assert.NotNull(invoice);
            Assert.Equal(3, invoice!.Items[0].Quantity);
            Assert.Equal(InvoiceType.Incoming, invoice.Type);
        }

        [Fact]
        public void Create_WithoutItems_ReturnsError()
        {
            (string? error, string number) = data.Invoices.Create(WarehouseTestData.Draft(InvoiceType.Incoming), data.Admin, false);
            Assert.NotNull(error);
            Assert.Equal(string.Empty, number);
        }

        [Fact]
        public void Create_UnknownCounterparty_ReturnsError()
        {
            Invoice draft = WarehouseTestData.Draft(InvoiceType.Incoming, ("EL-001", 1));
            draft.CounterpartyCode = "99999999";
            Assert.NotNull(data.Invoices.Create(draft, data.Admin, false).Item1);
        }

        [Fact]
        public void Create_UnknownProduct_ReturnsError()
        {
            Assert.NotNull(data.Invoices.Create(WarehouseTestData.Draft(InvoiceType.Incoming, ("NO-000", 1)), data.Admin, false).Item1);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public void Create_NonPositiveQuantity_ReturnsError(int quantity)
        {
            Assert.NotNull(data.Invoices.Create(WarehouseTestData.Draft(InvoiceType.Incoming, ("EL-001", quantity)), data.Admin, false).Item1);
        }

        [Fact]
        public void Create_DuplicateArticle_ReturnsError()
        {
            Assert.NotNull(data.Invoices.Create(
                WarehouseTestData.Draft(InvoiceType.Incoming, ("EL-001", 1), ("el-001", 2)), data.Admin, false).Item1);
        }

        [Fact]
        public void Create_FutureDate_ReturnsError()
        {
            Invoice draft = WarehouseTestData.Draft(InvoiceType.Incoming, ("EL-001", 1));
            draft.Date = DateTime.Today.AddDays(1);
            Assert.NotNull(data.Invoices.Create(draft, data.Admin, false).Item1);
        }

        // post

        [Fact]
        public void Post_Incoming_IncreasesStock()
        {
            string number = CreateDraft(InvoiceType.Incoming, ("EL-001", 5), ("EL-002", 3));

            Assert.Null(data.Invoices.Post(number, data.Storekeeper));

            Assert.Equal(15, data.Stock("EL-001"));
            Assert.Equal(8, data.Stock("EL-002"));
            Invoice invoice = data.Invoices.Find(number)!;
            Assert.Equal(InvoiceStatus.Posted, invoice.Status);
            Assert.Equal("worker", invoice.PostedBy);
            Assert.NotNull(invoice.PostedAt);
        }

        [Fact]
        public void Post_Outgoing_DecreasesStock()
        {
            string number = CreateDraft(InvoiceType.Outgoing, ("EL-001", 4));

            Assert.Null(data.Invoices.Post(number, data.Storekeeper));
            Assert.Equal(6, data.Stock("EL-001"));
        }

        [Fact]
        public void Post_OutgoingMoreThanStock_ReturnsError_AndStockUnchanged()
        {
            string number = CreateDraft(InvoiceType.Outgoing, ("EL-001", 2), ("EL-002", 50));

            Assert.NotNull(data.Invoices.Post(number, data.Admin));

            // no stock changed, not even for the first line that had enough
            Assert.Equal(10, data.Stock("EL-001"));
            Assert.Equal(5, data.Stock("EL-002"));
            Assert.Equal(InvoiceStatus.Draft, data.Invoices.Find(number)!.Status);
        }

        [Fact]
        public void Post_Twice_ReturnsError()
        {
            string number = CreateDraft(InvoiceType.Incoming, ("EL-001", 1));
            data.Invoices.Post(number, data.Admin);

            Assert.NotNull(data.Invoices.Post(number, data.Admin));
            Assert.Equal(11, data.Stock("EL-001"));
        }

        [Fact]
        public void Create_WithPost_PostsImmediately()
        {
            (string? error, string number) = data.Invoices.Create(WarehouseTestData.Draft(InvoiceType.Incoming, ("EL-002", 5)),
                data.Storekeeper, true);

            Assert.Null(error);
            Assert.Equal(InvoiceStatus.Posted, data.Invoices.Find(number)!.Status);
            Assert.Equal(10, data.Stock("EL-002"));
        }

        [Fact]
        public void Create_WithPost_NotEnoughStock_DoesNotCreateDraft()
        {
            (string? error, string number) = data.Invoices.Create(WarehouseTestData.Draft(InvoiceType.Outgoing, ("EL-002", 6)),
                data.Admin, true);

            Assert.NotNull(error);
            Assert.Equal(string.Empty, number);
            Assert.Empty(data.Invoices.GetInvoices());
        }

        // cancel

        [Fact]
        public void Cancel_PostedOutgoing_ReturnsStock()
        {
            string number = CreateDraft(InvoiceType.Outgoing, ("EL-001", 4));
            data.Invoices.Post(number, data.Admin);

            Assert.Null(data.Invoices.Cancel(number, data.Admin));

            Assert.Equal(10, data.Stock("EL-001"));
            Assert.Equal(InvoiceStatus.Cancelled, data.Invoices.Find(number)!.Status);
        }

        [Fact]
        public void Cancel_ByStorekeeper_IsDenied()
        {
            string number = CreateDraft(InvoiceType.Incoming, ("EL-001", 4));
            data.Invoices.Post(number, data.Storekeeper);

            Assert.NotNull(data.Invoices.Cancel(number, data.Storekeeper));
            Assert.Equal(InvoiceStatus.Posted, data.Invoices.Find(number)!.Status);
            Assert.Equal(14, data.Stock("EL-001"));
        }

        [Fact]
        public void Cancel_IncomingWhenGoodsAlreadyShipped_ReturnsError()
        {
            // 5 came in, then 12 of 15 were shipped - can't return 5 anymore
            string incoming = CreateDraft(InvoiceType.Incoming, ("EL-001", 5));
            data.Invoices.Post(incoming, data.Admin);
            string outgoing = CreateDraft(InvoiceType.Outgoing, ("EL-001", 12));
            data.Invoices.Post(outgoing, data.Admin);

            Assert.NotNull(data.Invoices.Cancel(incoming, data.Admin));
            Assert.Equal(3, data.Stock("EL-001"));
        }

        [Fact]
        public void Cancel_Draft_ReturnsError()
        {
            Assert.NotNull(data.Invoices.Cancel(CreateDraft(InvoiceType.Incoming, ("EL-001", 1)), data.Admin));
        }

        // delete

        [Fact]
        public void Delete_Draft_ByAdmin_RemovesInvoice()
        {
            string number = CreateDraft(InvoiceType.Incoming, ("EL-001", 1));

            Assert.Null(data.Invoices.Delete(number, data.Admin));
            Assert.Null(data.Invoices.Find(number));
        }

        [Fact]
        public void Delete_ByStorekeeper_IsDenied()
        {
            string number = CreateDraft(InvoiceType.Incoming, ("EL-001", 1));

            Assert.NotNull(data.Invoices.Delete(number, data.Storekeeper));
            Assert.NotNull(data.Invoices.Find(number));
        }

        [Fact]
        public void Delete_Posted_ReturnsError()
        {
            string number = CreateDraft(InvoiceType.Incoming, ("EL-001", 1));
            data.Invoices.Post(number, data.Admin);

            Assert.NotNull(data.Invoices.Delete(number, data.Admin));
        }

        // search and counterparties

        [Fact]
        public void IsCounterpartyUsed_TrueAfterInvoiceCreated()
        {
            Assert.False(data.Invoices.IsCounterpartyUsed("12345678"));
            CreateDraft(InvoiceType.Incoming, ("EL-001", 1));
            Assert.True(data.Invoices.IsCounterpartyUsed("12345678"));
        }

        [Fact]
        public void Matches_FiltersByTypeStatusDateAndText()
        {
            var invoice = new Invoice
            {
                Number = "ВН-0007", Type = InvoiceType.Outgoing, Status = InvoiceStatus.Posted,
                Date = new DateTime(2026, 11, 20), CounterpartyName = "ТОВ «Офіс-Партнер»", CounterpartyCode = "40987123"
            };

            Assert.True(InvoiceService.Matches(invoice, "0007", null, null, null, null));
            Assert.True(InvoiceService.Matches(invoice, "офіс", InvoiceType.Outgoing, InvoiceStatus.Posted,
                new DateTime(2026, 11, 1), new DateTime(2026, 11, 30)));
            Assert.False(InvoiceService.Matches(invoice, null, InvoiceType.Incoming, null, null, null));
            Assert.False(InvoiceService.Matches(invoice, null, null, InvoiceStatus.Draft, null, null));
            Assert.False(InvoiceService.Matches(invoice, null, null, null, new DateTime(2026, 11, 21), null));
        }
    }
}
