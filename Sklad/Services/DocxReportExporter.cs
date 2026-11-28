using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using sklad.Models;

namespace sklad.Services
{
    // saves a report to a Word file (docx) without extra libraries
    // docx is just a zip archive with xml files inside (Office Open XML)
    // minimum needed: [Content_Types].xml, _rels/.rels and word/document.xml
    public static class DocxReportExporter
    {
        const string Font = "Times New Roman";

        public static void Export(ReportData report, string filePath)
        {
            // write to a temp file first, so an old report isn't broken if something fails
            string tempPath = filePath + ".tmp";
            try
            {
                using (FileStream stream = new FileStream(tempPath, FileMode.Create))
                {
                    using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create))
                    {
                        AddFile(zip, "[Content_Types].xml", ContentTypesXml);
                        AddFile(zip, "_rels/.rels", RelationshipsXml);
                        AddFile(zip, "word/document.xml", BuildDocumentXml(report));
                    }
                }
                File.Move(tempPath, filePath, true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }

        // main xml of the document: title, table, totals
        public static string BuildDocumentXml(ReportData report)
        {
            StringBuilder body = new StringBuilder();
            body.Append(Paragraph(report.Title, true, 32, "center", 120));
            if (report.Subtitle != "")
            {
                body.Append(Paragraph(report.Subtitle, false, 24, "center", 120));
            }
            body.Append(Paragraph($"Сформовано: {report.CreatedAt:dd.MM.yyyy HH:mm}; користувач: {report.CreatedBy}", false, 20, "left", 120));

            body.Append(Table(report));
            body.Append(Paragraph("", false, 12, "left", 120)); // space after the table

            foreach (string line in report.Summary)
            {
                body.Append(Paragraph(line, true, 24, "left", 120));
            }
            if (report.Rows.Count == 0)
            {
                body.Append(Paragraph("Даних за вибраними умовами немає.", false, 24, "left", 120));
            }

            // landscape A4, margins 2 cm (sizes are in twips, 1 cm = 567 twips)
            body.Append("<w:sectPr><w:pgSz w:w=\"16838\" w:h=\"11906\" w:orient=\"landscape\"/>");
            body.Append("<w:pgMar w:top=\"1134\" w:right=\"1134\" w:bottom=\"1134\" w:left=\"1134\" w:header=\"709\" w:footer=\"709\" w:gutter=\"0\"/></w:sectPr>");

            return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
                + "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">"
                + "<w:body>" + body.ToString() + "</w:body></w:document>";
        }

        static string Table(ReportData report)
        {
            int tableWidth = 14570; // page width minus margins
            int columns = report.Columns.Count;
            if (columns == 0)
            {
                return "";
            }

            // width of every column is proportional to ColumnWidths
            double sum = 0;
            for (int i = 0; i < columns; i++)
            {
                sum += report.ColumnWidths.Count == columns ? report.ColumnWidths[i] : 1;
            }
            int[] widths = new int[columns];
            for (int i = 0; i < columns; i++)
            {
                double weight = report.ColumnWidths.Count == columns ? report.ColumnWidths[i] : 1;
                widths[i] = (int)(tableWidth * weight / sum);
            }

            StringBuilder xml = new StringBuilder();
            xml.Append("<w:tbl><w:tblPr><w:tblW w:w=\"" + tableWidth + "\" w:type=\"dxa\"/><w:tblBorders>");
            string[] sides = { "top", "left", "bottom", "right", "insideH", "insideV" };
            foreach (string side in sides)
            {
                xml.Append($"<w:{side} w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"000000\"/>");
            }
            xml.Append("</w:tblBorders></w:tblPr><w:tblGrid>");
            foreach (int w in widths)
            {
                xml.Append($"<w:gridCol w:w=\"{w}\"/>");
            }
            xml.Append("</w:tblGrid>");

            // header row, repeats on every page
            xml.Append("<w:tr><w:trPr><w:tblHeader/></w:trPr>");
            for (int c = 0; c < columns; c++)
            {
                xml.Append(Cell(report.Columns[c], widths[c], true));
            }
            xml.Append("</w:tr>");

            foreach (string[] row in report.Rows)
            {
                xml.Append("<w:tr>");
                for (int c = 0; c < columns; c++)
                {
                    string text = c < row.Length ? row[c] : "";
                    xml.Append(Cell(text, widths[c], false));
                }
                xml.Append("</w:tr>");
            }
            xml.Append("</w:tbl>");
            return xml.ToString();
        }

        static string Cell(string text, int width, bool header)
        {
            string shading = header ? "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"D9E2EA\"/>" : "";
            string align = header ? "center" : "left";
            return $"<w:tc><w:tcPr><w:tcW w:w=\"{width}\" w:type=\"dxa\"/>{shading}</w:tcPr>"
                + Paragraph(text, header, 22, align, 0)
                + "</w:tc>";
        }

        // one paragraph. size is in half points (24 = 12 pt)
        static string Paragraph(string text, bool bold, int size, string align, int spaceAfter)
        {
            string boldTag = bold ? "<w:b/>" : "";
            return $"<w:p><w:pPr><w:spacing w:after=\"{spaceAfter}\"/><w:jc w:val=\"{align}\"/></w:pPr>"
                + $"<w:r><w:rPr><w:rFonts w:ascii=\"{Font}\" w:hAnsi=\"{Font}\" w:cs=\"{Font}\"/>{boldTag}<w:sz w:val=\"{size}\"/></w:rPr>"
                + $"<w:t xml:space=\"preserve\">{Escape(text)}</w:t></w:r></w:p>";
        }

        // < > & and quotes are special in xml, so they are replaced
        static string Escape(string text)
        {
            if (text == null)
            {
                return "";
            }
            return text.Replace("&", "&amp;")
                       .Replace("<", "&lt;")
                       .Replace(">", "&gt;")
                       .Replace("\"", "&quot;")
                       .Replace("'", "&apos;");
        }

        static void AddFile(ZipArchive zip, string name, string content)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name);
            using (StreamWriter writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
            {
                writer.Write(content);
            }
        }

        const string ContentTypesXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
            + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
            + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
            + "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>"
            + "</Types>";

        const string RelationshipsXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
            + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>"
            + "</Relationships>";
    }
}
