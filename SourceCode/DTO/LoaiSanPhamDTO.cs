using System.ComponentModel.DataAnnotations;

namespace SmartShop.DTO;

public sealed class LoaiSanPhamDTO
{
    [Required(ErrorMessage = "Vui lòng nhập mã loại sản phẩm.")]
    [StringLength(6, ErrorMessage = "Mã loại tối đa 6 ký tự.")]
    public string MaLoai { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên danh mục.")]
    [StringLength(100, ErrorMessage = "Tên danh mục tối đa 100 ký tự.")]
    public string TenLoai { get; set; } = string.Empty;

    public bool TrangThai { get; set; } = true;
}
