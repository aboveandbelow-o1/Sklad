using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;
using sklad.Services;
using sklad.ViewModels;

namespace sklad.Tests
{
    // fake dialogs: return prepared answers instead of opening real windows
    public class FakeDialogService : IDialogService
    {
        public bool CreateResult { get; set; }
        public string? SavePath { get; set; }
        public int CreateCalls { get; set; }

        public bool ShowCreateInvoice(CreateInvoiceViewModel viewModel)
        {
            CreateCalls++;
            return CreateResult;
        }

        public string? AskSaveFilePath(string defaultFileName, string filter)
        {
            return SavePath;
        }

        public bool PrintReport(ReportData report)
        {
            return true;
        }

        public void OpenFile(string path)
        {
        }
    }

    public class CreateInvoiceViewModelTests : IDisposable
    {
        WarehouseTestData data = new WarehouseTestData();
        FakeMessageService messages = new FakeMessageService();

        public void Dispose()
        {
            data.Dispose();
        }

        CreateInvoiceViewModel Create(InvoiceType type)
        {
            return new CreateInvoiceViewModel(type, data.Storekeeper, data.Invoices, data.Products, data.Counterparties, data.Access, messages);
        }

        static void AddLine(CreateInvoiceViewModel vm, string article, string quantity)
        {
            foreach (var product in vm.Products)
            {
                if (product.Article == article)
                {
                    vm.SelectedProduct = product;
                }
            }
            vm.QuantityText = quantity;
            vm.AddItemCommand.Execute(null);
        }

        [Fact]
        public void SelectingProduct_FillsCatalogPrice()
        {
            CreateInvoiceViewModel vm = Create(InvoiceType.Incoming);
            AddLine(vm, "EL-001", "");

            Assert.Contains("450", vm.PriceText);
            Assert.Contains("10", vm.StockText);
        }

        [Fact]
        public void AddItem_SameProductTwice_MergesQuantity()
        {
            CreateInvoiceViewModel vm = Create(InvoiceType.Incoming);
            AddLine(vm, "EL-001", "2");
            AddLine(vm, "EL-001", "3");

            Assert.Single(vm.Items);
            Assert.Equal(5, vm.Items[0].Quantity);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("-1")]
        [InlineData("abc")]
        [InlineData("1,5")]
        public void AddItem_InvalidQuantity_ShowsError(string quantity)
        {
            CreateInvoiceViewModel vm = Create(InvoiceType.Incoming);
            AddLine(vm, "EL-001", quantity);

            Assert.Empty(vm.Items);
            Assert.True(vm.HasError);
        }

        [Fact]
        public void AddItem_OutgoingMoreThanStock_ShowsError()
        {
            CreateInvoiceViewModel vm = Create(InvoiceType.Outgoing);
            AddLine(vm, "EL-002", "6"); // only 5 on stock

            Assert.Empty(vm.Items);
            Assert.Contains("Недостатньо", vm.ErrorText);
        }

        [Fact]
        public void Save_WithoutCounterparty_ShowsError_AndDoesNotClose()
        {
            CreateInvoiceViewModel vm = Create(InvoiceType.Incoming);
            bool closed = false;
            vm.CloseRequested += result => closed = true;
            AddLine(vm, "EL-001", "1");

            vm.SaveDraftCommand.Execute(null);

            Assert.False(closed);
            Assert.True(vm.HasError);
        }

        [Fact]
        public void SaveAndPost_ValidInvoice_ClosesAndChangesStock()
        {
            CreateInvoiceViewModel vm = Create(InvoiceType.Incoming);
            bool closedWithTrue = false;
            vm.CloseRequested += result => closedWithTrue = result;
            vm.SelectedCounterparty = vm.Counterparties[0];
            AddLine(vm, "EL-001", "4");

            vm.SaveAndPostCommand.Execute(null);

            Assert.True(closedWithTrue);
            Assert.Equal("ПН-0001", vm.CreatedNumber);
            Assert.Equal(14, data.Stock("EL-001"));
        }
    }

    public class InvoiceManagementViewModelTests : IDisposable
    {
        WarehouseTestData data = new WarehouseTestData();
        FakeMessageService messages = new FakeMessageService();
        FakeDialogService dialogs = new FakeDialogService();

        public void Dispose()
        {
            data.Dispose();
        }

        InvoiceManagementViewModel Create(UserSession session)
        {
            return new InvoiceManagementViewModel(session, data.Invoices, data.Products, data.Counterparties, data.Access, messages, dialogs);
        }

        [Fact]
        public void Storekeeper_CannotCancelOrDelete()
        {
            InvoiceManagementViewModel vm = Create(data.Storekeeper);

            Assert.True(vm.CanCreate);
            Assert.True(vm.CanPost);
            Assert.False(vm.CanCancel);
            Assert.False(vm.CanDelete);
        }

        [Fact]
        public void PostCommand_PostsSelectedDraft()
        {
            string number = data.Invoices.Create(WarehouseTestData.Draft(InvoiceType.Incoming, ("EL-001", 2)), data.Admin, false).Item2;
            InvoiceManagementViewModel vm = Create(data.Admin);
            foreach (var invoice in vm.Invoices)
            {
                if (invoice.Number == number)
                {
                    vm.SelectedInvoice = invoice;
                }
            }

            vm.PostCommand.Execute(null);

            Assert.Equal(InvoiceStatus.Posted, data.Invoices.Find(number)!.Status);
            Assert.Equal(12, data.Stock("EL-001"));
        }

        [Fact]
        public void CreateCommand_OpensDialog()
        {
            InvoiceManagementViewModel vm = Create(data.Storekeeper);

            vm.NewIncomingCommand.Execute(null);

            Assert.Equal(1, dialogs.CreateCalls);
        }
    }
}
