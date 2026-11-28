using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;

namespace sklad.Services
{
    // checks what each role is allowed to do
    // services call Demand() before doing something, so hidden buttons are not the only protection
    public class AccessControlService
    {
        Dictionary<Role, List<Permission>> rolePermissions;

        public AccessControlService()
        {
            rolePermissions = new Dictionary<Role, List<Permission>>();

            // storekeeper makes and posts invoices, but can't cancel / delete them or edit counterparties
            rolePermissions[Role.Storekeeper] = new List<Permission>
            {
                Permission.ViewInvoices,
                Permission.CreateInvoice,
                Permission.PostInvoice,
                Permission.ViewCounterparties,
                Permission.ViewReports,
                Permission.ExportReports
            };

            // admin can do everything
            rolePermissions[Role.Administrator] = new List<Permission>
            {
                Permission.ViewInvoices,
                Permission.CreateInvoice,
                Permission.PostInvoice,
                Permission.CancelInvoice,
                Permission.DeleteInvoice,
                Permission.ViewCounterparties,
                Permission.EditCounterparties,
                Permission.ViewReports,
                Permission.ExportReports
            };
        }

        public bool HasPermission(UserSession? session, Permission permission)
        {
            if (session == null)
            {
                return false;
            }
            if (!rolePermissions.ContainsKey(session.User.Role))
            {
                return false;
            }
            return rolePermissions[session.User.Role].Contains(permission);
        }

        // same as HasPermission, but writes the refusal to the audit log
        public bool Demand(UserSession? session, Permission permission, string action, string target)
        {
            if (HasPermission(session, permission))
            {
                return true;
            }

            string role = session == null ? "без входу" : session.User.RoleDisplay;
            AuditLog.Record(action, target, "Відмовлено", $"Немає дозволу «{GetPermissionName(permission)}» для ролі {role}.");
            return false;
        }

        public static string GetPermissionName(Permission permission)
        {
            switch (permission)
            {
                case Permission.ViewInvoices: return "Перегляд накладних";
                case Permission.CreateInvoice: return "Створення накладних";
                case Permission.PostInvoice: return "Проведення накладних";
                case Permission.CancelInvoice: return "Скасування накладних";
                case Permission.DeleteInvoice: return "Видалення накладних";
                case Permission.ViewCounterparties: return "Перегляд контрагентів";
                case Permission.EditCounterparties: return "Редагування контрагентів";
                case Permission.ViewReports: return "Перегляд звітів";
                case Permission.ExportReports: return "Експорт звітів";
                default: return permission.ToString();
            }
        }
    }
}
