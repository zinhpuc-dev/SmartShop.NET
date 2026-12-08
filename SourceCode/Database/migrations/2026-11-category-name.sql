-- Run once after the existing SmartShop schema has been created.
-- Adds readable category names without dropping or rewriting existing records.
USE quan_ly_cua_hang_dien_tu;

SET @has_ten_loai = (
    SELECT COUNT(*)
    FROM information_schema.columns
    WHERE table_schema = DATABASE()
      AND table_name = 'LOAI_SAN_PHAM'
      AND column_name = 'TenLoai'
);

SET @category_name_migration = IF(
    @has_ten_loai = 0,
    'ALTER TABLE LOAI_SAN_PHAM ADD COLUMN TenLoai VARCHAR(100) NULL AFTER MaLoai',
    'SELECT 1'
);
PREPARE category_name_statement FROM @category_name_migration;
EXECUTE category_name_statement;
DEALLOCATE PREPARE category_name_statement;

UPDATE LOAI_SAN_PHAM
SET TenLoai = CASE MaLoai
    WHEN 'L00001' THEN 'Điện thoại'
    WHEN 'L00002' THEN 'Điện thoại'
    WHEN 'L00003' THEN 'Laptop'
    WHEN 'L00004' THEN 'Laptop'
    WHEN 'L00005' THEN 'Máy tính bảng'
    WHEN 'L00006' THEN 'Tai nghe & âm thanh'
    WHEN 'L00007' THEN 'Chuột máy tính'
    WHEN 'L00008' THEN 'Bàn phím'
    WHEN 'L00009' THEN 'Màn hình'
    WHEN 'L00010' THEN 'Lưu trữ'
    ELSE CONCAT('Danh mục ', MaLoai)
END
WHERE TenLoai IS NULL OR TRIM(TenLoai) = '';

ALTER TABLE LOAI_SAN_PHAM MODIFY COLUMN TenLoai VARCHAR(100) NOT NULL;
