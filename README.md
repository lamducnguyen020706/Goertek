# GTM · Goertek Task Management

GTM quản lý công việc định kỳ tại trạm. Giao diện chạy trong trình duyệt trên chính máy vận hành. Tiến trình GTM chạy bộ lập lịch, lưu kết quả và tệp nộp cục bộ, rồi ghi kết quả sang Excel. Các gói dưới đây đã kèm runtime.

| Máy vận hành | Bản tải | Cách mở sau khi giải nén |
|---|---|---|
| Windows x64 | [GTM Demo](downloads/GTM-Demo-win-x64.zip) | Mở `GTM-Demo/GTM.exe`. PIN demo **246810**. |
| Windows x64 | [GTM](downloads/GTM-win-x64.zip) | Mở `GTM/GTM.exe` trong thư mục có quyền ghi. |
| Mac Apple Silicon | [GTM cho Apple Silicon](downloads/GTM-osx-arm64.zip) | Mở `GTM.app` hoặc `Start Demo.command`. |
| Mac Intel | [GTM cho Intel](downloads/GTM-osx-x64.zip) | Mở `GTM.app` hoặc `Start Demo.command`. |

Nếu bị giới hạn tải 50 MB, tải [ZIP phần 1](downloads/GTM-Windows-1.zip) và [ZIP phần 2](downloads/GTM-Windows-2.zip). Trong Windows Explorer, chọn **Extract All** cho từng ZIP và đặt **cùng một thư mục đích** cho cả hai. Sau khi giải nén cả hai, mở `GTM/GTM.exe` trong thư mục đích.

![Màn hình chính Công việc hôm nay](docs/screenshots/14-today-1920.png)

## Bắt đầu

1. GTM mở **Công việc hôm nay** với tiến độ trong ngày và đồng hồ đếm ngược tới công việc kế tiếp. Khi lịch trống, bạn có thể chọn **Thêm công việc** ngay tại đây. Hoặc chọn **Quản lý công việc → Thêm công việc**. Trạm mới yêu cầu tạo PIN quản lý. Có thể thêm nhân viên và thiết lập giờ bắt đầu hai ca ngay trong biểu mẫu, hoặc qua **Cài đặt**.
2. Nhập tên, người phụ trách, ca, chu kỳ, ngày và giờ thực hiện. Chỉ đặt hạn nộp hoặc yêu cầu tệp khi công việc có quy định đó. Chọn **Lưu và kích hoạt** để lập lịch, hoặc **Lưu nháp** để bổ sung sau. Định nghĩa đang chờ ghi Excel hiển thị trạng thái riêng.
3. Khi đến giờ, mở **Cảnh báo** hoặc **Công việc hôm nay**, chọn **Nộp công việc**. Biểu mẫu điền sẵn người phụ trách. Chọn người thực hiện thay nếu cần, thêm tệp theo quy định rồi nộp. **Không phát sinh** yêu cầu ghi chú.
4. Lần nộp thành công kết thúc lượt và giải quyết cảnh báo tương ứng. Nếu Excel đang khóa, kết quả và tệp vẫn nằm trong máy. Khi ghi được, GTM tự cập nhật dấu ✓ vào các sổ đang chứa lượt.
5. Chọn **Tiến độ công việc** để mở một ô lịch tuần, tháng hoặc quý. Trong **Tổng quan**, bấm thẻ chỉ số để xem đúng các lượt đóng góp. **Lịch sử thực hiện** cho phép tra cứu kết quả, tải tệp và xuất CSV.
6. Đóng tab vẫn giữ bộ lập lịch trong tiến trình GTM. Trên Windows, **Cài đặt → Giám sát và khởi động** cho phép giữ máy thức và tự chạy sau khi đăng nhập (bản sản xuất). Nhấp đúp biểu tượng GTM trong khay hệ thống để mở lại. Trên Mac, dùng **Open GTM.command** hoặc **Start Demo.command** theo phiên đang dùng. **Thoát GTM** dừng theo dõi. Khi mở lại, GTM khôi phục các lượt đến giờ còn chờ.

Dữ liệu Windows nằm trong thư mục giải nén. Trên Mac, GTM dùng thư mục dữ liệu cá nhân do hệ điều hành cấp, dưới `Goertek/GTM/Production` hoặc `Goertek/GTM/DEMO`. **Cài đặt** hiển thị đường dẫn workbook và nơi lưu tệp. Dữ liệu thử và dữ liệu sản xuất độc lập.

## Thiết bị, sao lưu và cập nhật

Đèn đã chọn là **LTD-1101J có còi**. Chọn thử âm thanh để nghe trên máy tính. Mục mô phỏng cho phép kiểm tra trạng thái yêu cầu báo động của ứng dụng. Việc điều khiển đèn thật cần xác định model bộ giao tiếp giữa máy tính và đèn, giao thức và kênh điều khiển, sau đó chạy thử tại trạm. Sổ trạng thái hiển thị rõ chế độ mô phỏng hoặc chưa kết nối.

**Cài đặt → Sao lưu** tạo ZIP của SQLite, cấu hình, workbook và các tệp thuộc mọi phiên bản nộp. Trong **Cài đặt** của trình duyệt, **Khôi phục bản sao riêng** yêu cầu quyền quản lý, sao lưu hiện trạng rồi giải nén và kiểm tra tính toàn vẹn tại thư mục mới. Hãy thoát phiên đang chạy trước khi mở bản phục hồi. Quản lý có thể thay đổi thời gian giữ nhật ký và bản sao, mặc định 30 ngày. Thư mục `recovery` chứa tệp dở dang được giữ lại sau sự cố.

Để chuyển máy hoặc ổ đĩa, thoát GTM và sao chép nguyên thư mục. Khi cập nhật, sao lưu trước, giải nén bản phát hành vào thư mục mới và chuyển `data`, `attachments`, `config`, `backups`, `recovery` và `DEMO` (nếu dùng) khi GTM đã dừng. Nếu đã chọn workbook ngoài, sao chép tệp đó và chọn lại đường dẫn. Bật lại tùy chọn tự khởi chạy ở đường dẫn mới.

PIN được lưu dạng PBKDF2 có salt trong SQLite. Sau nhiều lần sai, ứng dụng tăng thời gian chờ. Phiên quản lý hết hạn sau 10 phút. Khi mất PIN, người quản lý trạm có thể giữ bản sao nguyên thư mục hiện tại và dùng một bộ sao lưu tin cậy có PIN đã biết trong thư mục riêng. Bản sao lưu chỉ chứa dữ liệu đến thời điểm sao lưu. Trường hợp không có bản sao phù hợp cần người quản trị dữ liệu hỗ trợ khôi phục ngoại tuyến. Mã nhân viên dùng để ghi nhận người thao tác trên máy dùng chung.

## Mã nguồn và build

Cài .NET SDK 10.0.404 hoặc bản vá cùng dải 10.0.4xx trên máy phát triển. Từ thư mục chứa solution chạy PowerShell:

```powershell
dotnet restore PTCC.slnx --locked-mode
dotnet run -c Release --project tests/PTCC.Checks -- .
dotnet publish src/PTCC.Desktop -c Release -r win-x64 --self-contained true -o out/GTM
```

Chạy `tools/package.ps1` từ thư mục repo để kiểm thử và tạo ZIP. Máy vận hành chỉ cần thư mục phát hành. Tên PTCC trong các đường dẫn dự án và tên cơ sở dữ liệu được giữ cho hợp đồng dữ liệu. Tên ứng dụng và tệp thực thi là GTM.

Thử migration tùy chọn trên máy phát triển có Python và openpyxl 3.1.5:

```sh
python -m unittest discover -s tests
python tools/migrate.py demo/original/PTCC_MASTER.xlsx out/migrated-demo
```

[Hợp đồng dữ liệu](docs/DATA.md) · [Kiểm thử và nghiệm thu tại trạm](docs/VERIFICATION.md)

Trên macOS hoặc Linux, sau khi restore solution, chạy `tools/package-macos.sh osx-arm64` hoặc `tools/package-macos.sh osx-x64`. Gói macOS chưa được ký bằng Developer ID hoặc công chứng Apple. Việc khởi chạy trên máy vận hành phụ thuộc chính sách phần mềm của đơn vị.

[Hướng dẫn demo](docs/DEMO-QUICKSTART.md) · [Định nghĩa chỉ số](docs/ANALYTICS.md) · [Bằng chứng và giới hạn của bản 0.3](docs/ACCEPTANCE-0.3.md)
