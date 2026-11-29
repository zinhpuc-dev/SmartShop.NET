SmartShop - Source Code

Frontend: React + TypeScript in Frontend\User, Frontend\Admin, and Frontend\Shared.
Backend: ASP.NET Core Web API in Backend.
Database: run the two SQL scripts in the sibling ..\Database folder, in the order listed in S4_Nhom05_HD_CaiDat.docx.

To run locally, open PowerShell in this folder and run .\run-local.ps1. The script builds and starts the API and Vite, using SQL Server Express at localhost\SQLEXPRESS with Windows Authentication. It requires Node.js LTS, .NET 10 SDK, and permission for the current Windows account to access database SmartShop.

If port 5173 is occupied, Vite chooses another port. Open the URL printed in the terminal. Backend health and database checks are available at http://127.0.0.1:5080/api/health and http://127.0.0.1:5080/api/database.

Customer registration, login, order history, and saved addresses use the SQL database. Seed customers have no password; register with an email that is not already in Customers. Admin login and online payment are not integrated.
Gia ban tu dong tinh tu gia von va ty le lai (%) khi them hoac sua san pham. Cong thuc: Gia ban = Gia von x (1 + ty le lai / 100).

Product detail update: after the two main database scripts, run ..\Database\CapNhat_ChiTietSanPham.sql in SSMS to add the AirPods Pro 2 image, description, and specifications to existing SmartShop data. This update can be run again safely.
