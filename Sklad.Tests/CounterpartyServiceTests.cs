using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;
using sklad.Services;

namespace sklad.Tests
{
    public class CounterpartyServiceTests : IDisposable
    {
        TempDir dir = new TempDir();

        public void Dispose()
        {
            dir.Dispose();
        }

        CounterpartyService Create()
        {
            return new CounterpartyService(dir.FullPath, seedDemoData: false);
        }

        static Counterparty Sample(string code = "12345678")
        {
            return new Counterparty { Code = code, Name = "ТОВ «Тест»", Phone = "+380 50 123 45 67", Address = "м. Кременчук" };
        }

        [Fact]
        public void FirstRun_WithDemoData_CreatesCounterparties()
        {
            Assert.NotEmpty(new CounterpartyService(dir.FullPath).GetAll());
        }

        [Fact]
        public void Add_ValidCounterparty_IsSavedAndLoadedAgain()
        {
            Assert.Null(Create().Add(Sample()));

            // new service reads counterparties.json again
            Counterparty? loaded = Create().Find("12345678");
            Assert.NotNull(loaded);
            Assert.Equal("ТОВ «Тест»", loaded!.Name);
        }

        [Theory]
        [InlineData("")]
        [InlineData("1234567")]      // 7 digits
        [InlineData("12345678901")]  // 11 digits
        [InlineData("1234567A")]     // letter
        public void Add_InvalidCode_ReturnsError(string code)
        {
            Assert.NotNull(Create().Add(Sample(code)));
        }

        [Fact]
        public void Add_TenDigitTaxNumber_IsAccepted()
        {
            Assert.Null(Create().Add(Sample("1234567890")));
        }

        [Fact]
        public void Add_DuplicateCode_ReturnsError()
        {
            CounterpartyService service = Create();
            service.Add(Sample());

            Assert.NotNull(service.Add(Sample()));
            Assert.Single(service.GetAll());
        }

        [Fact]
        public void Add_EmptyName_ReturnsError()
        {
            Counterparty c = Sample();
            c.Name = "   ";
            Assert.NotNull(Create().Add(c));
        }

        [Fact]
        public void Add_PhoneWithLetters_ReturnsError()
        {
            Counterparty c = Sample();
            c.Phone = "тел. 123";
            Assert.NotNull(Create().Add(c));
        }

        [Fact]
        public void Update_ChangesNameButKeepsCode()
        {
            CounterpartyService service = Create();
            service.Add(Sample());
            Counterparty changed = Sample();
            changed.Name = "ТОВ «Нова назва»";

            Assert.Null(service.Update(changed));
            Assert.Equal("ТОВ «Нова назва»", service.Find("12345678")!.Name);
        }

        [Fact]
        public void Delete_UsedInInvoices_ReturnsError()
        {
            CounterpartyService service = Create();
            service.Add(Sample());

            Assert.NotNull(service.Delete("12345678", code => true));
            Assert.NotNull(service.Find("12345678"));
        }

        [Fact]
        public void Delete_NotUsed_RemovesCounterparty()
        {
            CounterpartyService service = Create();
            service.Add(Sample());

            Assert.Null(service.Delete("12345678", code => false));
            Assert.Null(service.Find("12345678"));
        }

        [Fact]
        public void Matches_FindsByNameCodeOrPhone()
        {
            Counterparty c = Sample();
            Assert.True(CounterpartyService.Matches(c, "тест"));
            Assert.True(CounterpartyService.Matches(c, "5678"));
            Assert.True(CounterpartyService.Matches(c, "123 45"));
            Assert.False(CounterpartyService.Matches(c, "Полтава"));
        }
    }
}
