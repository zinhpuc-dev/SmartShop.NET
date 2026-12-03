using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using SmartShop.DTO;

namespace SmartShop.Admin.Components.Pages;

internal static class ThongKeExcel
{
    private static readonly XNamespace Sheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace OfficeRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Content = "http://schemas.openxmlformats.org/package/2006/content-types";

    public static byte[] Tao(ThongKeBanHangDTO summary, ThongKePhanTichDTO analysis)
    {
        List<object?[]> rows =
        [
            ["SMARTSHOP - BÁO CÁO THỐNG KÊ"],
            ["Từ ngày", summary.From.ToString("yyyy-MM-dd"), "Đến ngày", summary.To.AddDays(-1).ToString("yyyy-MM-dd")],
            ["Đơn hoàn thành", summary.OrderCount, "Hóa đơn", summary.InvoiceCount, "Sản phẩm bán", summary.ProductsSold],
            ["Doanh thu", summary.Revenue, "Chi phí nhập hàng", summary.ReceivingCost, "Chênh lệch", summary.Difference],
            [],
            ["TỔNG TIỀN HÓA ĐƠN THEO NHÂN VIÊN VÀ QUÝ"],
            ["Mã", "Tên", "Quý 1", "Quý 2", "Quý 3", "Quý 4", "Tổng cộng"]
        ];
        ThemDong(rows, analysis.Employees);
        rows.Add([]);
        rows.Add(["TỔNG TIỀN HÓA ĐƠN THEO KHÁCH HÀNG VÀ QUÝ"]);
        rows.Add(["Mã", "Tên", "Quý 1", "Quý 2", "Quý 3", "Quý 4", "Tổng cộng"]);
        ThemDong(rows, analysis.Customers);
        rows.Add([]);
        rows.Add(["TỔNG TIỀN HÓA ĐƠN THEO SẢN PHẨM VÀ QUÝ"]);
        rows.Add(["Mã", "Tên", "Quý 1", "Quý 2", "Quý 3", "Quý 4", "Tổng cộng"]);
        ThemDong(rows, analysis.Products);

        XDocument sheet = new(new XElement(Sheet + "worksheet",
            new XElement(Sheet + "sheetData", rows.Select((row, index) => new XElement(Sheet + "row",
                new XAttribute("r", index + 1), row.Select((value, column) => TaoO(value, index + 1, column + 1)))))));
        using MemoryStream stream = new();
        using (ZipArchive archive = new(stream, ZipArchiveMode.Create, true))
        {
            GhiXml(archive, "[Content_Types].xml", new XDocument(new XElement(Content + "Types",
                new XElement(Content + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(Content + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                new XElement(Content + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(Content + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")))));
            GhiXml(archive, "_rels/.rels", new XDocument(new XElement(PackageRel + "Relationships",
                new XElement(PackageRel + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"), new XAttribute("Target", "xl/workbook.xml")))));
            GhiXml(archive, "xl/workbook.xml", new XDocument(new XElement(Sheet + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", OfficeRel),
                new XElement(Sheet + "sheets", new XElement(Sheet + "sheet", new XAttribute("name", "Báo cáo"), new XAttribute("sheetId", 1), new XAttribute(OfficeRel + "id", "rId1"))))));
            GhiXml(archive, "xl/_rels/workbook.xml.rels", new XDocument(new XElement(PackageRel + "Relationships",
                new XElement(PackageRel + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"), new XAttribute("Target", "worksheets/sheet1.xml")))));
            GhiXml(archive, "xl/worksheets/sheet1.xml", sheet);
        }
        return stream.ToArray();
    }

    private static void ThemDong(List<object?[]> rows, List<TongTienTheoDoiTuongDTO> values)
    {
        foreach (var row in values) rows.Add([row.Code, row.Name, row.Q1, row.Q2, row.Q3, row.Q4, row.Total]);
    }

    private static XElement? TaoO(object? value, int row, int column)
    {
        if (value is null) return null;
        string address = TenCot(column) + row.ToString(CultureInfo.InvariantCulture);
        if (value is string text)
            return new XElement(Sheet + "c", new XAttribute("r", address), new XAttribute("t", "inlineStr"),
                new XElement(Sheet + "is", new XElement(Sheet + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), text)));
        return new XElement(Sheet + "c", new XAttribute("r", address),
            new XElement(Sheet + "v", Convert.ToString(value, CultureInfo.InvariantCulture)));
    }

    private static string TenCot(int column)
    {
        string name = "";
        while (column > 0) { column--; name = (char)('A' + column % 26) + name; column /= 26; }
        return name;
    }

    private static void GhiXml(ZipArchive archive, string path, XDocument document)
    {
        ZipArchiveEntry entry = archive.CreateEntry(path);
        using Stream output = entry.Open();
        using XmlWriter writer = XmlWriter.Create(output, new XmlWriterSettings { Encoding = new System.Text.UTF8Encoding(false), Indent = true, CloseOutput = false });
        document.Save(writer);
    }
}
