/* Add product details for the existing SmartShop database. Safe to run repeatedly. */
USE SmartShop;
GO

UPDATE dbo.Products
SET Description = N'Tai nghe không dây chống ồn chủ động, hỗ trợ Âm thanh thích ứng và Nhận biết cuộc hội thoại. Bản USB-C có khả năng chống bụi, mồ hôi và nước chuẩn IP54 cho tai nghe và hộp sạc.'
    + NCHAR(10) + N'Thông số kỹ thuật'
    + NCHAR(10) + N'Chip xử lý: Apple H2'
    + NCHAR(10) + N'Chống ồn: Chủ động, Transparency và Âm thanh thích ứng'
    + NCHAR(10) + N'Kết nối: Bluetooth; hộp sạc MagSafe USB-C'
    + NCHAR(10) + N'Kháng bụi và nước: IP54 (phiên bản USB-C)'
    + NCHAR(10) + N'Tương thích: Thiết bị Apple và Bluetooth; một số tính năng cần thiết bị Apple tương thích',
    ImageUrl = N'https://www.apple.com/newsroom/images/2023/09/apple-introduces-new-airpods-pro-2nd-generation/article/Apple-AirPods-Pro-2nd-generation-USB-C-connection-230912_inline.jpg.large.jpg',
    UpdatedAt = SYSUTCDATETIME()
WHERE ProductCode = 'SP019'
  AND ProductName = N'AirPods Pro 2';

IF @@ROWCOUNT = 0
    THROW 51001, N'Không tìm thấy sản phẩm SP019 (AirPods Pro 2) trong dbo.Products.', 1;
GO
