using System.ComponentModel.DataAnnotations;
using SmartShop.DTO.Contracts;

namespace SmartShop.DTO;

public sealed record KhachHangDTO(string Code, string Name, string Phone, string Email, string Address) : IHoSoLienHe;

public sealed record DonHangKhachHangDTO(string MaDon, DateTime NgayLap, string TrangThai, string DiaChiGiaoHang, decimal TongTien);

public sealed record LichSuMuaHangDTO(List<DonHangKhachHangDTO> DonHang, int SoDonThanhCong, decimal TongTienDaMua);

public sealed class DuLieuKhachHang : IValidatableObject
{
    [Required(ErrorMessage = "Vui lòng nhập mã khách hàng.")]
    [StringLength(8, ErrorMessage = "Mã khách hàng tối đa 8 ký tự.")]
    [RegularExpression(@"[A-Za-z0-9_-]+", ErrorMessage = "Mã khách hàng chỉ gồm chữ không dấu, số, dấu gạch ngang hoặc gạch dưới.")]
    public string Code { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Họ tên cần từ 2 đến 150 ký tự.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [RegularExpression(@"0[0-9]{9}", ErrorMessage = "Số điện thoại gồm 10 số, bắt đầu bằng 0.")]
    public string Phone { get; set; } = "";

    [StringLength(255, ErrorMessage = "Email tối đa 255 ký tự.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ.")]
    [StringLength(300, ErrorMessage = "Địa chỉ tối đa 300 ký tự.")]
    public string Address { get; set; } = "";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(Email) && !new EmailAddressAttribute().IsValid(Email.Trim()))
            yield return new ValidationResult("Email không đúng định dạng.", [nameof(Email)]);
    }

    public static DuLieuKhachHang TuDuLieu(KhachHangDTO value) => new()
    {
        Code = value.Code, Name = value.Name, Phone = value.Phone,
        Email = value.Email, Address = value.Address
    };
}
