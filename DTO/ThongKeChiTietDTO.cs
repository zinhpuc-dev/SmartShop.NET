namespace SmartShop.DTO;

public sealed record TongTienTheoDoiTuongDTO(string Code, string Name, decimal Q1, decimal Q2, decimal Q3, decimal Q4)
{
    public decimal Total => Q1 + Q2 + Q3 + Q4;
}

public sealed record ThongKePhanTichDTO(
    IReadOnlyList<TongTienTheoDoiTuongDTO> Employees,
    IReadOnlyList<TongTienTheoDoiTuongDTO> Customers,
    IReadOnlyList<TongTienTheoDoiTuongDTO> Products);
