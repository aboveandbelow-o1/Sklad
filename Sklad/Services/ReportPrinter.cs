using System;
using System.Collections.Generic;
using System.Linq;
using System.Printing;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using sklad.Models;

namespace sklad.Services
{
    // pdf is made with the "Microsoft Print to PDF" printer that is built into Windows 10/11
    // report -> FlowDocument -> PrintDialog, windows asks where to save the file
    public static class ReportPrinter
    {
        public static bool PrintToPdf(ReportData report)
        {
            PrintDialog dialog = new PrintDialog();
            SelectPdfPrinter(dialog);
            if (dialog.ShowDialog() != true)
            {
                return false;
            }

            FlowDocument document = CreateDocument(report);
            // page size = size of the printer page
            document.PageWidth = dialog.PrintableAreaWidth;
            document.PageHeight = dialog.PrintableAreaHeight;
            document.ColumnWidth = dialog.PrintableAreaWidth;

            IDocumentPaginatorSource source = document;
            dialog.PrintDocument(source.DocumentPaginator, report.Title);
            return true;
        }

        public static FlowDocument CreateDocument(ReportData report)
        {
            FlowDocument document = new FlowDocument();
            document.FontFamily = new FontFamily("Times New Roman");
            document.FontSize = 12;
            document.PagePadding = new Thickness(48);

            Paragraph title = new Paragraph(new Run(report.Title));
            title.FontSize = 18;
            title.FontWeight = FontWeights.Bold;
            title.TextAlignment = TextAlignment.Center;
            document.Blocks.Add(title);

            if (report.Subtitle != "")
            {
                Paragraph subtitle = new Paragraph(new Run(report.Subtitle));
                subtitle.TextAlignment = TextAlignment.Center;
                document.Blocks.Add(subtitle);
            }

            Paragraph info = new Paragraph(new Run($"Сформовано: {report.CreatedAt:dd.MM.yyyy HH:mm}; користувач: {report.CreatedBy}"));
            info.FontSize = 10;
            document.Blocks.Add(info);

            Table table = new Table();
            table.CellSpacing = 0;
            table.BorderBrush = Brushes.Black;
            table.BorderThickness = new Thickness(0.5);

            for (int i = 0; i < report.Columns.Count; i++)
            {
                double weight = report.ColumnWidths.Count == report.Columns.Count ? report.ColumnWidths[i] : 1;
                TableColumn column = new TableColumn();
                column.Width = new GridLength(weight, GridUnitType.Star);
                table.Columns.Add(column);
            }

            TableRowGroup rows = new TableRowGroup();
            rows.Rows.Add(CreateRow(report.Columns.ToArray(), true));
            foreach (string[] values in report.Rows)
            {
                rows.Rows.Add(CreateRow(values, false));
            }
            table.RowGroups.Add(rows);
            document.Blocks.Add(table);

            foreach (string line in report.Summary)
            {
                Paragraph p = new Paragraph(new Run(line));
                p.FontWeight = FontWeights.Bold;
                p.Margin = new Thickness(0, 4, 0, 0);
                document.Blocks.Add(p);
            }
            return document;
        }

        static TableRow CreateRow(string[] values, bool header)
        {
            TableRow row = new TableRow();
            foreach (string value in values)
            {
                Paragraph text = new Paragraph(new Run(value));
                text.Margin = new Thickness(0);

                TableCell cell = new TableCell(text);
                cell.BorderBrush = Brushes.Black;
                cell.BorderThickness = new Thickness(0.5);
                cell.Padding = new Thickness(4, 2, 4, 2);
                cell.FontSize = 10;
                if (header)
                {
                    cell.FontWeight = FontWeights.Bold;
                    cell.Background = new SolidColorBrush(Color.FromRgb(0xD9, 0xE2, 0xEA));
                }
                row.Cells.Add(cell);
            }
            return row;
        }

        // if there is a pdf printer, select it right away (user can still change it)
        static void SelectPdfPrinter(PrintDialog dialog)
        {
            try
            {
                LocalPrintServer server = new LocalPrintServer();
                foreach (PrintQueue queue in server.GetPrintQueues())
                {
                    if (queue.Name.Contains("PDF", StringComparison.OrdinalIgnoreCase))
                    {
                        dialog.PrintQueue = queue;
                        break;
                    }
                }
            }
            catch (Exception)
            {
                // printing service doesn't work - keep the default printer
            }
        }
    }
}
