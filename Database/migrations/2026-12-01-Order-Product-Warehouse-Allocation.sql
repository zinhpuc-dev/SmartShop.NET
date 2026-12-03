-- Additive migration: records which warehouse supplied each product line in an order.
-- Apply once to the SmartShop database before using automatic multi-warehouse dispatch.

CREATE TABLE `CHI_TIET_XUAT_KHO_DON_HANG` (
    `MaDH` CHAR(8) NOT NULL,
    `MaSP` CHAR(8) NOT NULL,
    `MaKho` CHAR(6) NOT NULL,
    `SoLuong` INT NOT NULL,
    PRIMARY KEY (`MaDH`, `MaSP`, `MaKho`),
    CONSTRAINT `CK_CTXKDH_SoLuong` CHECK (`SoLuong` > 0),
    CONSTRAINT `FK_CTXKDH_ChiTietDonHang` FOREIGN KEY (`MaDH`, `MaSP`)
        REFERENCES `CHI_TIET_DON_HANG` (`MaDH`, `MaSP`),
    CONSTRAINT `FK_CTXKDH_TonKho` FOREIGN KEY (`MaKho`, `MaSP`)
        REFERENCES `TON_KHO` (`MaKho`, `MaSP`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- Existing orders are unchanged. The mapping is written when an order first moves to shipping.
-- Rollback only when no dispatch allocation history needs to be retained:
-- DROP TABLE `CHI_TIET_XUAT_KHO_DON_HANG`;
