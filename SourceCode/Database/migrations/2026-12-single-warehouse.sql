-- Consolidate every warehouse into the shared K00001 warehouse.
-- Run once after backing up the database. This preserves total stock and receipt/order history.

START TRANSACTION;

INSERT INTO KHO (MaKho, TenKho)
VALUES ('K00001', 'Kho chung')
ON DUPLICATE KEY UPDATE TenKho = VALUES(TenKho);

DROP TEMPORARY TABLE IF EXISTS _TON_KHO_GOP;
CREATE TEMPORARY TABLE _TON_KHO_GOP AS
SELECT MaSP, SUM(SoLuongTon) AS SoLuongTon
FROM TON_KHO
GROUP BY MaSP;

DELETE FROM TON_KHO;
INSERT INTO TON_KHO (MaKho, MaSP, SoLuongTon)
SELECT 'K00001', MaSP, SoLuongTon
FROM _TON_KHO_GOP;

UPDATE PHIEU_NHAP SET MaKho = 'K00001';

SET @co_cot_ma_kho := (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = DATABASE()
      AND TABLE_NAME = 'DON_HANG'
      AND COLUMN_NAME = 'MaKho'
);
SET @sql_gop_don_hang := IF(
    @co_cot_ma_kho > 0,
    'UPDATE DON_HANG SET MaKho = ''K00001''',
    'SELECT 1'
);
PREPARE gop_don_hang FROM @sql_gop_don_hang;
EXECUTE gop_don_hang;
DEALLOCATE PREPARE gop_don_hang;

DELETE FROM KHO WHERE MaKho <> 'K00001';
DROP TEMPORARY TABLE _TON_KHO_GOP;

COMMIT;
