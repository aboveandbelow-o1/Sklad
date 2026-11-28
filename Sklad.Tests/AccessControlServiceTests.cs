using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;
using sklad.Services;

namespace sklad.Tests
{
    public class AccessControlServiceTests
    {
        AccessControlService access = new AccessControlService();
        UserSession admin = new UserSession(new User { Login = "admin", Role = Role.Administrator });
        UserSession worker = new UserSession(new User { Login = "worker", Role = Role.Storekeeper });

        [Fact]
        public void Administrator_HasAllPermissions()
        {
            foreach (Permission permission in Enum.GetValues(typeof(Permission)))
            {
                Assert.True(access.HasPermission(admin, permission));
            }
        }

        [Theory]
        [InlineData(Permission.CreateInvoice)]
        [InlineData(Permission.PostInvoice)]
        [InlineData(Permission.ViewReports)]
        [InlineData(Permission.ExportReports)]
        public void Storekeeper_CanCreateAndPostInvoicesAndExportReports(Permission permission)
        {
            Assert.True(access.HasPermission(worker, permission));
        }

        [Theory]
        [InlineData(Permission.CancelInvoice)]
        [InlineData(Permission.DeleteInvoice)]
        [InlineData(Permission.EditCounterparties)]
        public void Storekeeper_CannotCancelDeleteOrEditCounterparties(Permission permission)
        {
            Assert.False(access.HasPermission(worker, permission));
        }

        [Fact]
        public void NoSession_HasNoPermissions()
        {
            Assert.False(access.HasPermission(null, Permission.ViewInvoices));
        }

        [Fact]
        public void Demand_ReturnsFalse_ForForbiddenAction()
        {
            Assert.False(access.Demand(worker, Permission.DeleteInvoice, "Видалення накладної", "ПН-0001"));
        }
    }
}
