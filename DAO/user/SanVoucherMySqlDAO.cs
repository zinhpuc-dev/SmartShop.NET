using System.Security.Cryptography;
using MySql.Data.MySqlClient;
using SmartShop.DTO;
using SmartShop.DTO.Contracts;

namespace SmartShop.DAO;

public sealed class SanVoucherMySqlDAO(string connectionString) : ISanVoucherDAO
{
    private static readonly TimeSpan ThoiGianLuotChoi = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ThoiGianNhanThuong = TimeSpan.FromDays(7);

    public LuotSanVoucherDTO BatDau(string soDienThoai, DateTime ngayGio)
    {
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlTransaction transaction = connection.BeginTransaction();

        const string existingSql = "SELECT g.MaLuot,g.SoLanMo,g.ODaMo,g.TrangThai,g.ViTriTrung,g.MaVoucher,g.ThoiGianTao,g.HanNhan,v.MaCode " +
            "FROM LUOT_SAN_VOUCHER g JOIN VOUCHER v ON v.MaVoucher=g.MaVoucher " +
            "WHERE g.SoDienThoai=@Phone AND g.NgayChoi=@PlayDate FOR UPDATE";
        using (MySqlCommand existing = new(existingSql, connection, transaction))
        {
            existing.Parameters.AddWithValue("@Phone", soDienThoai);
            existing.Parameters.AddWithValue("@PlayDate", ngayGio.Date);
            using MySqlDataReader reader = existing.ExecuteReader();
            if (reader.Read())
            {
                long id = reader.GetInt64("MaLuot");
                int opens = reader.GetInt32("SoLanMo");
                int opened = reader.GetInt32("ODaMo");
                string status = reader.GetString("TrangThai");
                int target = reader.GetInt32("ViTriTrung");
                DateTime created = reader.GetDateTime("ThoiGianTao");
                DateTime claimUntil = reader.GetDateTime("HanNhan");
                string? code = status == "Thang" && claimUntil >= ngayGio ? reader.GetString("MaCode") : null;
                reader.Close();

                if (status == "DangChoi" && created.Add(ThoiGianLuotChoi) < ngayGio)
                {
                    status = "HetHan";
                    using MySqlCommand expire = new("UPDATE LUOT_SAN_VOUCHER SET TrangThai='HetHan' WHERE MaLuot=@Id", connection, transaction);
                    expire.Parameters.AddWithValue("@Id", id);
                    expire.ExecuteNonQuery();
                }
                else if (status == "Thang" && claimUntil < ngayGio)
                {
                    status = "HetHan";
                    using MySqlCommand expire = new("UPDATE LUOT_SAN_VOUCHER SET TrangThai='HetHan' WHERE MaLuot=@Id", connection, transaction);
                    expire.Parameters.AddWithValue("@Id", id);
                    expire.ExecuteNonQuery();
                }
                transaction.Commit();
                return new LuotSanVoucherDTO(id, opens, opened, status, code, status == "Thang" && claimUntil >= ngayGio ? target : null);
            }
        }

        const string voucherSql = "SELECT v.MaVoucher FROM VOUCHER v JOIN KHUYEN_MAI k ON k.MaKM=v.MaKM " +
            "WHERE v.TrangThai=1 AND k.TrangThai=1 AND v.NgayBatDau<=@Now AND v.NgayKetThuc>=@Now " +
            "AND k.NgayBatDau<=@Now AND k.NgayKetThuc>=@Now " +
            "AND v.SoLuong>v.SoLuongDaSuDung+(SELECT COUNT(*) FROM LUOT_SAN_VOUCHER g WHERE g.MaVoucher=v.MaVoucher " +
            "AND ((g.TrangThai='Thang' AND g.HanNhan>=@Now) OR (g.TrangThai='DangChoi' AND g.ThoiGianTao>=@ActiveSince))) " +
            "ORDER BY RAND() LIMIT 1 FOR UPDATE";
        string? voucherId;
        using (MySqlCommand select = new(voucherSql, connection, transaction))
        {
            select.Parameters.AddWithValue("@Now", ngayGio);
            select.Parameters.AddWithValue("@ActiveSince", ngayGio.Subtract(ThoiGianLuotChoi));
            voucherId = select.ExecuteScalar()?.ToString();
        }
        if (string.IsNullOrWhiteSpace(voucherId))
            throw new InvalidOperationException("Hiện chưa có voucher hoạt động để săn. Vui lòng quay lại sau.");

        const string insertSql = "INSERT INTO LUOT_SAN_VOUCHER (SoDienThoai,NgayChoi,ViTriTrung,ODaMo,SoLanMo,MaVoucher,TrangThai,ThoiGianTao,HanNhan) " +
            "VALUES (@Phone,@PlayDate,@Target,0,0,@Voucher,'DangChoi',@Now,@ClaimUntil)";
        using MySqlCommand insert = new(insertSql, connection, transaction);
        insert.Parameters.AddWithValue("@Phone", soDienThoai);
        insert.Parameters.AddWithValue("@PlayDate", ngayGio.Date);
        insert.Parameters.AddWithValue("@Target", RandomNumberGenerator.GetInt32(9));
        insert.Parameters.AddWithValue("@Voucher", voucherId);
        insert.Parameters.AddWithValue("@Now", ngayGio);
        insert.Parameters.AddWithValue("@ClaimUntil", ngayGio.Add(ThoiGianNhanThuong));
        insert.ExecuteNonQuery();
        long newId = insert.LastInsertedId;
        transaction.Commit();
        return new LuotSanVoucherDTO(newId, 0, 0, "DangChoi", null);
    }

    public LuotSanVoucherDTO MoO(long maLuot, string soDienThoai, int viTriO, DateTime ngayGio)
    {
        if (viTriO is < 0 or > 8) throw new ArgumentOutOfRangeException(nameof(viTriO));
        using MySqlConnection connection = new(connectionString);
        connection.Open();
        using MySqlTransaction transaction = connection.BeginTransaction();

        const string readSql = "SELECT g.MaLuot,g.ViTriTrung,g.SoLanMo,g.ODaMo,g.TrangThai,g.ThoiGianTao,g.HanNhan,v.MaCode " +
            "FROM LUOT_SAN_VOUCHER g JOIN VOUCHER v ON v.MaVoucher=g.MaVoucher " +
            "WHERE g.MaLuot=@Id AND g.SoDienThoai=@Phone AND g.NgayChoi=@PlayDate FOR UPDATE";
        long id;
        int target, opens, opened;
        string status;
        DateTime created, claimUntil;
        string code;
        using (MySqlCommand read = new(readSql, connection, transaction))
        {
            read.Parameters.AddWithValue("@Id", maLuot);
            read.Parameters.AddWithValue("@Phone", soDienThoai);
            read.Parameters.AddWithValue("@PlayDate", ngayGio.Date);
            using MySqlDataReader reader = read.ExecuteReader();
            if (!reader.Read()) throw new InvalidOperationException("Không tìm thấy lượt chơi hôm nay.");
            id = reader.GetInt64("MaLuot");
            target = reader.GetInt32("ViTriTrung");
            opens = reader.GetInt32("SoLanMo");
            opened = reader.GetInt32("ODaMo");
            status = reader.GetString("TrangThai");
            created = reader.GetDateTime("ThoiGianTao");
            claimUntil = reader.GetDateTime("HanNhan");
            code = reader.GetString("MaCode");
        }

        if (status == "DangChoi" && created.Add(ThoiGianLuotChoi) < ngayGio)
        {
            status = "HetHan";
            using MySqlCommand expire = new("UPDATE LUOT_SAN_VOUCHER SET TrangThai='HetHan' WHERE MaLuot=@Id", connection, transaction);
            expire.Parameters.AddWithValue("@Id", id);
            expire.ExecuteNonQuery();
        }
        else if (status == "DangChoi" && (opened & (1 << viTriO)) == 0)
        {
            opens++;
            opened |= 1 << viTriO;
            status = viTriO == target ? "Thang" : opens >= 3 ? "Thua" : "DangChoi";
            claimUntil = status == "Thang" ? ngayGio.Add(ThoiGianNhanThuong) : claimUntil;
            const string updateSql = "UPDATE LUOT_SAN_VOUCHER SET ODaMo=@Opened,SoLanMo=@Opens,TrangThai=@Status,HanNhan=@ClaimUntil WHERE MaLuot=@Id";
            using MySqlCommand update = new(updateSql, connection, transaction);
            update.Parameters.AddWithValue("@Opened", opened);
            update.Parameters.AddWithValue("@Opens", opens);
            update.Parameters.AddWithValue("@Status", status);
            update.Parameters.AddWithValue("@ClaimUntil", claimUntil);
            update.Parameters.AddWithValue("@Id", id);
            update.ExecuteNonQuery();
        }

        transaction.Commit();
        return new LuotSanVoucherDTO(id, opens, opened, status, status == "Thang" && claimUntil >= ngayGio ? code : null,
            status == "Thang" && claimUntil >= ngayGio ? target : null);
    }
}
