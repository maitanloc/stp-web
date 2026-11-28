@echo off
chcp 65001 >nul
title STP Archive - Cập nhật và Khởi động lại dịch vụ

:: Kiểm tra quyền Administrator, nếu chưa có thì tự động xin cấp quyền qua PowerShell
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo Yêu cầu quyền Quản trị viên (Administrator)...
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process cmd -ArgumentList '/c `\"%~f0`\"' -Verb RunAs"
    exit /b
)

cd /d "%~dp0"
echo ========================================================
echo   ĐANG CẬP NHẬT VÀ KHỞI ĐỘNG LẠI STP ARCHIVE API...
echo ========================================================
echo.
echo 1. Đang dừng dịch vụ StpApiService...
net stop StpApiService
timeout /t 2 /nobreak >nul

echo.
echo 2. Đang đóng gói Frontend (Vue 3 + Vite)...
call npm --prefix src\Stp.Web run build
if %errorLevel% neq 0 (
    echo [CẢNH BÁO] Build frontend có lỗi!
)

echo.
echo 3. Đang đồng bộ tài nguyên tĩnh và games...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Copy-Item -Recurse -Force 'src\Stp.Web\dist\*' 'src\Stp.Api\wwwroot\'; Copy-Item -Recurse -Force 'src\Stp.Web\public\js\games' 'src\Stp.Api\wwwroot\js\'; if (Test-Path 'C:\Users\maita\Documents\StpWeb\src\Stp.Api\wwwroot') { Copy-Item -Recurse -Force 'src\Stp.Api\wwwroot\*' 'C:\Users\maita\Documents\StpWeb\src\Stp.Api\wwwroot\' }"

echo.
echo 4. Đang build bản mới nhất của hệ thống C#...
dotnet build StpSuite.sln -c Debug
if %errorLevel% neq 0 (
    echo [LỖI] Build thất bại! Đang khởi động lại bản trước...
    net start StpApiService
    pause
    exit /b %errorLevel%
)

echo.
echo 5. Đang đồng bộ nhị phân C# sang thư mục triển khai dự phòng...
powershell -NoProfile -ExecutionPolicy Bypass -Command "if (Test-Path 'C:\Users\maita\Documents\StpWeb\src\Stp.Api\bin\Debug\net10.0') { Copy-Item -Recurse -Force 'src\Stp.Api\bin\Debug\net10.0\*' 'C:\Users\maita\Documents\StpWeb\src\Stp.Api\bin\Debug\net10.0\' }"

echo.
echo 6. Đang khởi động lại dịch vụ và nạp mã nguồn mới...
net start StpApiService
echo.
echo ========================================================
echo   DỊCH VỤ ĐÃ CẬP NHẬT VÀ KHỞI ĐỘNG LẠI THÀNH CÔNG!
echo   Mã nguồn mới nhất đã được nạp lên Link hệ thống.
echo   Local:  http://localhost:5215
echo   Ngrok:  https://small-rectified-enlarged.ngrok-free.dev
echo ========================================================
echo.
pause
