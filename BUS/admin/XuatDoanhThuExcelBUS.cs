using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Security;
using SmartShop.DTO;

namespace SmartShop.BUS;

public sealed class XuatDoanhThuExcelBUS
{
    private static readonly string[] SheetNames = ["Tổng quan", "Doanh thu tháng", "Theo nhân viên", "Theo khách hàng", "Theo sản phẩm"];

    public byte[] TaoBangThongKe(
        ThongKeBanHangDTO summary,
        IReadOnlyList<DoanhThuThangDTO> monthlyRevenue,
        ThongKePhanTichDTO analysis)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, true))
        {
            var contentTypes = new StringBuilder("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
            var workbook = new StringBuilder("<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
            var relationships = new StringBuilder("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            var workbookRelationships = new StringBuilder("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");

            for (var index = 0; index < SheetNames.Length; index++)
            {
                var sheetId = index + 1;
                workbook.Append("<sheet name=\"").Append(Escape(SheetNames[index])).Append("\" sheetId=\"").Append(sheetId)
                    .Append("\" r:id=\"rId").Append(sheetId).Append("\"/>");
                workbookRelationships.Append("<Relationship Id=\"rId").Append(sheetId)
                    .Append("\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet")
                    .Append(sheetId).Append(".xml\"/>");
                contentTypes.Append("<Override PartName=\"/xl/worksheets/sheet").Append(sheetId)
                    .Append(".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            }
            workbook.Append("</sheets></workbook>");
            workbookRelationships.Append("<Relationship Id=\"rId6\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
            workbookRelationships.Append("</Relationships>");
            contentTypes.Append("</Types>");

            AddXml(archive, "[Content_Types].xml", contentTypes.ToString());
            AddXml(archive, "_rels/.rels", relationships.ToString());
            AddXml(archive, "xl/workbook.xml", workbook.ToString());
            AddXml(archive, "xl/_rels/workbook.xml.rels", workbookRelationships.ToString());
            AddXml(archive, "xl/styles.xml", StylesXml);
            AddSheet(archive, 1, TaoTongQuan(summary), [30, 24], false);
            AddSheet(archive, 2, TaoDoanhThuThang(monthlyRevenue), [22, 24]);
            AddSheet(archive, 3, TaoBangDoiTuong(analysis.Employees), [18, 34, 20, 20, 20, 20, 22]);
            AddSheet(archive, 4, TaoBangDoiTuong(analysis.Customers), [18, 34, 20, 20, 20, 20, 22]);
            AddSheet(archive, 5, TaoBangDoiTuong(analysis.Products), [18, 38, 20, 20, 20, 20, 22]);
        }
        return output.ToArray();
    }

    private static IReadOnlyList<IReadOnlyList<Cell>> TaoTongQuan(ThongKeBanHangDTO summary) =>
    [
        [Cell.Header("Chỉ số"), Cell.Header("Giá trị")],
        [Cell.Label("Từ ngày"), Cell.Text(summary.From.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture))],
        [Cell.Label("Đến ngày"), Cell.Text(summary.To.AddDays(-1).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture))],
        [Cell.Label("Đơn hoàn thành"), Cell.Count(summary.OrderCount)],
        [Cell.Label("Hóa đơn liên quan"), Cell.Count(summary.InvoiceCount)],
        [Cell.Label("Sản phẩm đã bán"), Cell.Count(summary.ProductsSold)],
        [Cell.Label("Doanh thu"), Cell.Currency(summary.Revenue)],
        [Cell.Label("Chi phí nhập hàng"), Cell.Currency(summary.ReceivingCost)],
        [Cell.Label("Chênh lệch thu – nhập"), Cell.Currency(summary.Difference)]
    ];

    private static IReadOnlyList<IReadOnlyList<Cell>> TaoDoanhThuThang(IReadOnlyList<DoanhThuThangDTO> rows)
    {
        List<IReadOnlyList<Cell>> result = [[Cell.Header("Tháng"), Cell.Header("Doanh thu")]];
        result.AddRange(rows.OrderBy(row => row.Month).Select(row => (IReadOnlyList<Cell>)[Cell.Text($"Tháng {row.Month}"), Cell.Currency(row.Revenue)]));
        return result;
    }

    private static IReadOnlyList<IReadOnlyList<Cell>> TaoBangDoiTuong(IReadOnlyList<TongTienTheoDoiTuongDTO> rows)
    {
        List<IReadOnlyList<Cell>> result = [[Cell.Header("Mã"), Cell.Header("Tên"), Cell.Header("Quý 1"), Cell.Header("Quý 2"), Cell.Header("Quý 3"), Cell.Header("Quý 4"), Cell.Header("Tổng")]];
        result.AddRange(rows.Select(row => (IReadOnlyList<Cell>)[Cell.Text(row.Code), Cell.Text(row.Name), Cell.Currency(row.Q1), Cell.Currency(row.Q2), Cell.Currency(row.Q3), Cell.Currency(row.Q4), Cell.Currency(row.Total)]));
        return result;
    }

    private static void AddSheet(ZipArchive archive, int sheetId, IReadOnlyList<IReadOnlyList<Cell>> rows, IReadOnlyList<double> widths, bool enableFilter = true)
    {
        var sheet = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetViews><sheetView showGridLines=\"0\" workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><sheetFormatPr defaultRowHeight=\"22\"/><cols>");
        for (var index = 0; index < widths.Count; index++)
            sheet.Append("<col min=\"").Append(index + 1).Append("\" max=\"").Append(index + 1).Append("\" width=\"").Append(widths[index].ToString(CultureInfo.InvariantCulture)).Append("\" customWidth=\"1\"/>");
        sheet.Append("</cols><sheetData>");
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            sheet.Append("<row r=\"").Append(rowIndex + 1).Append('"');
            if (rowIndex == 0) sheet.Append(" ht=\"30\" customHeight=\"1\"");
            sheet.Append('>');
            for (var columnIndex = 0; columnIndex < rows[rowIndex].Count; columnIndex++)
            {
                var cell = rows[rowIndex][columnIndex];
                var style = cell.Style;
                if (rowIndex > 0 && rowIndex % 2 == 0)
                    style = cell.Style switch { 0 => 5, 2 => 6, 3 => 7, _ => cell.Style };
                cell = cell with { Style = style };
                sheet.Append("<c r=\"").Append(ColumnName(columnIndex + 1)).Append(rowIndex + 1).Append("\" s=\"").Append(cell.Style).Append('"');
                if (cell.IsNumber) sheet.Append("><v>").Append(cell.Value).Append("</v></c>");
                else sheet.Append(" t=\"inlineStr\"><is><t xml:space=\"preserve\">").Append(Escape(cell.Value)).Append("</t></is></c>");
            }
            sheet.Append("</row>");
        }
        sheet.Append("</sheetData>");
        if (enableFilter && rows.Count > 0) sheet.Append("<autoFilter ref=\"A1:").Append(ColumnName(rows[0].Count)).Append(rows.Count).Append("\"/>");
        sheet.Append("</worksheet>");
        AddXml(archive, $"xl/worksheets/sheet{sheetId}.xml", sheet.ToString());
    }

    private static string ColumnName(int column)
    {
        var name = "";
        while (column > 0) { column--; name = (char)('A' + column % 26) + name; column /= 26; }
        return name;
    }

    private static string Escape(string? value) => SecurityElement.Escape(value ?? "") ?? "";

    private static void AddXml(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private const string StylesXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
          <numFmts count="1"><numFmt numFmtId="164" formatCode="#,##0 &quot;₫&quot;"/></numFmts>
          <fonts count="3"><font><sz val="11"/><name val="Aptos"/><color rgb="FF243247"/></font><font><b/><sz val="11"/><name val="Aptos"/><color rgb="FFFFFFFF"/></font><font><b/><sz val="11"/><name val="Aptos"/><color rgb="FF26364A"/></font></fonts>
          <fills count="5"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF25364B"/><bgColor indexed="64"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFEAF0F6"/><bgColor indexed="64"/></patternFill></fill><fill><patternFill patternType="solid"><fgColor rgb="FFF5F8FC"/><bgColor indexed="64"/></patternFill></fill></fills>
          <borders count="2"><border><left/><right/><top/><bottom/><diagonal/></border><border><left/><right/><top/><bottom style="thin"><color rgb="FFD7E0EA"/></bottom><diagonal/></border></borders>
          <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
          <cellXfs count="8"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="2" borderId="1" xfId="0" applyFont="1" applyFill="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center" vertical="center" wrapText="1"/></xf><xf numFmtId="3" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="0" fontId="2" fillId="3" borderId="0" xfId="0" applyFont="1" applyFill="1"/><xf numFmtId="0" fontId="0" fillId="4" borderId="1" xfId="0" applyFill="1" applyBorder="1"/><xf numFmtId="3" fontId="0" fillId="4" borderId="1" xfId="0" applyNumberFormat="1" applyFill="1" applyBorder="1"/><xf numFmtId="164" fontId="0" fillId="4" borderId="1" xfId="0" applyNumberFormat="1" applyFill="1" applyBorder="1"/></cellXfs>
          <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
        </styleSheet>
        """;

    private sealed record Cell(string Value, bool IsNumber, int Style)
    {
        public static Cell Text(string? value) => new(value ?? "", false, 0);
        public static Cell Header(string value) => new(value, false, 1);
        public static Cell Count<T>(T value) where T : IFormattable => new(value.ToString(null, CultureInfo.InvariantCulture), true, 2);
        public static Cell Currency<T>(T value) where T : IFormattable => new(value.ToString(null, CultureInfo.InvariantCulture), true, 3);
        public static Cell Label(string value) => new(value, false, 4);
    }
}
