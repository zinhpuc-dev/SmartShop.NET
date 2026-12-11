// Mục đích: Model dữ liệu cho các trang quản trị dạng bảng dùng chung.
namespace SmartShop.Web.Models;

public sealed class AdminSectionViewModel
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string[] Columns { get; init; }
    public required string[][] Rows { get; init; }
    public string Notice { get; init; } = "Dữ liệu được đọc từ SQL Server.";
    public (string Label, string Value, string Note)[] Metrics { get; init; } = [];
    public string? From { get; init; }
    public string? To { get; init; }
}
