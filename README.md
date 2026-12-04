# GTM · Goertek Task Management

Ứng dụng WPF cho máy Windows x64 ở đầu chuyền. GTM dùng múi giờ Việt Nam, SQLite để lưu nghiệp vụ, Excel để trao đổi định nghĩa và kết quả, và thư mục cục bộ để lưu tệp nộp. Nhân viên vận hành ứng dụng ngoại tuyến.

**[Tải bản demo sẵn dữ liệu](https://github.com/lamducnguyen020706/Goertek/raw/refs/heads/main/downloads/GTM-Demo-win-x64.zip)** · **[Tải GTM cho Windows x64](https://github.com/lamducnguyen020706/Goertek/raw/refs/heads/main/downloads/GTM-win-x64.zip)**. Giải nén toàn bộ ZIP rồi mở `GTM/GTM.exe`.

## Bắt đầu

1. Giải nén **toàn bộ** ZIP vào thư mục riêng có quyền ghi. Chạy `GTM.exe`. Muốn thử file demo người dùng đã cung cấp, thoát GTM qua **Thoát GTM**, rồi chạy `Start Demo.cmd`. Tiêu đề có chữ DEMO và dữ liệu nằm trong thư mục con `DEMO`.
2. Trong **Cài đặt → Lịch ca**, tạo PIN quản lý gồm 6–64 chữ số và chọn ngày hiệu lực, giờ bắt đầu ca ngày và ca đêm. Ca đêm thuộc ngày bắt đầu ca. Bản mới mặc định tiếng Việt, giao diện sáng và nhắc lại sau 10 phút.
3. Thêm mã nhân viên trong **Cài đặt → Nhân viên**. Chọn **Công việc**, mở một dòng và điền người phụ trách, quy tắc lịch, ca, giờ và chính sách tệp. Xem lịch sắp tới, chọn kích hoạt rồi lưu. Excel cần ghi thành công để lịch mới có hiệu lực.
4. Khi có cảnh báo, nhấn **Xác nhận** cho đúng lượt. GTM ghi nhận hành động tại trạm cùng thời gian. Màn hình và loa vẫn báo nếu còn lượt khác cần nhận. Sau một khoảng nhắc, công việc chưa nộp sẽ báo lại.
5. Mở lượt tại màn hình trực, ô ngày trên dashboard hoặc lịch sử. Kiểm tra **ngày làm việc và ca**, giữ người được giao hoặc chọn **Người khác thực hiện**, thêm tệp bằng hộp chọn hoặc kéo thả. Chọn **Không phát sinh** và ghi lý do khi đã kiểm tra mà không có dữ liệu. Người làm thay cũng cần ghi lý do. Quy định tệp bắt buộc áp dụng cho cả hai kết quả.
6. Sau khi GTM ghi nhận nộp thành công cục bộ, có thể đóng Excel để GTM tự đồng bộ. Xem hàng đợi ở cuối cửa sổ hoặc dùng **Cài đặt → Đồng bộ ngay**. Quản lý có thể sửa bản đã nộp, ghi lý do và xem lại các phiên bản tệp trong lịch sử. Nếu Excel và quản lý cùng sửa một định nghĩa, xem **Sửa đổi đang chờ** để hủy yêu cầu cũ rồi sửa lại trên dữ liệu hiện hành.
7. F11 bật/tắt toàn màn hình. Nút đóng cửa sổ đưa GTM vào khay hệ thống. Nhấp đúp biểu tượng để mở lại. **Thoát GTM** dừng giám sát sau xác nhận. Trong tùy chỉnh có công tắc khởi chạy sau đăng nhập và giữ máy thức khi theo dõi. Giám sát trực tiếp cần máy đang bật và có phiên Windows đã đăng nhập.

## Thiết bị, sao lưu và cập nhật

Đèn đã chọn là **LTD-1101J có còi**. Chọn thử âm thanh để nghe trên máy tính. Mục mô phỏng cho phép kiểm tra trạng thái yêu cầu báo động của ứng dụng. Việc điều khiển đèn thật cần xác định model bộ giao tiếp giữa máy tính và đèn, giao thức và kênh điều khiển, sau đó chạy thử tại trạm. Sổ trạng thái hiển thị rõ chế độ mô phỏng hoặc chưa kết nối.

**Cài đặt → Sao lưu** tạo ZIP của SQLite, cấu hình, workbook và các tệp thuộc mọi phiên bản nộp. **Khôi phục bản sao riêng** yêu cầu quyền quản lý, sao lưu hiện trạng rồi giải nén và kiểm tra tính toàn vẹn tại thư mục mới. Hãy thoát phiên đang chạy trước khi mở bản phục hồi. Quản lý có thể thay đổi thời gian giữ nhật ký và bản sao, mặc định 30 ngày. Thư mục `recovery` chứa tệp dở dang được giữ lại sau sự cố.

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

Bản cập nhật 0.2.1 có [hướng dẫn demo](docs/DEMO-QUICKSTART.md), [từ điển chỉ số](docs/ANALYTICS.md) và [báo cáo nghiệm thu còn thiếu](docs/REBUILD-VERIFICATION.md).
