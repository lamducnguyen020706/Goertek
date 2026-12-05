# Nghiệm thu GTM 0.3 preview

## Giao diện và dữ liệu

Windows dùng GTM.exe và khay hệ thống. Windows và macOS dùng chung giao diện HTML/CSS/JavaScript được nhúng trong ứng dụng, chạy trên địa chỉ loopback của máy. Cách này cho phép dùng cùng một màn hình cho hai hệ điều hành và kiểm thử các thao tác qua trình duyệt. Công cụ quản trị WPF trên Windows tiếp tục truy cập cùng Station và cùng khóa truy cập SQLite. Một bộ lập lịch đánh giá giờ hẹn độc lập với tab đang mở. Phiên trình duyệt dùng khóa ngẫu nhiên theo lần khởi chạy.

Đã đối chiếu workbook nguồn 1.2 và mẫu vận hành 2.0. Cả hai có Tasks, Month, Quarter. Bản nguồn có 9 định nghĩa, 15 cột Tasks và 168 dấu lịch sử được ghi trong manifest chuyển đổi. Mẫu vận hành có mã lượt, ngày làm việc, ca, thời gian theo lịch, hạn hoàn thành và dấu trạng thái trong hai sổ. Ma trận tuần được tạo từ lượt đã lưu. Sổ dùng ngày làm việc để xử lý ca qua nửa đêm. Ô trên giao diện dùng ngày hẹn thực tế. Chi tiết lượt hiển thị cả hai.

Khi nâng cấp Windows, sao lưu rồi thoát GTM và chuyển nguyên workspace sang thư mục bản mới theo README. Giữ SQLite phiên bản 2, thời gian nhận cũ, các phiên bản kết quả và tệp. Cấu hình demo chỉ được ghi vào workbook nội bộ của workspace demo. Lịch sử minh họa được tạo bằng cùng đường nộp dùng cho sản xuất.

## Kết quả theo 15 tiêu chí

| # | Tiêu chí | Kết quả | Bằng chứng và phạm vi |
|---|---|---|---|
| 1 | Chất lượng so với dashboard tham chiếu | PARTIAL | Đã xem ảnh render của hai giao diện, bố cục bảng, thẻ, nhãn lọc và màu chữ đang chọn. Tệp HTML và hình dashboard đích riêng biệt không có trong bộ đính kèm hiện tại để đối chiếu trực tiếp. |
| 2 | Giao diện nhất quán | PASS | Sáu màn hình vận hành dùng chung thành phần, biến màu và điều hướng. Đã duyệt cả sáu trong ba ngôn ngữ. Phạm vi này là giao diện vận hành chung. |
| 3 | Nộp một lần để hoàn thành | PASS | Trình duyệt nộp cả lượt có tệp và lượt không bắt buộc tệp, đổi người thực hiện, kiểm tra ngay bản ghi lưu. |
| 4 | Bỏ bước xác nhận | PASS | Cả hai lượt nộp trực tiếp. Bộ kiểm tra lõi xác minh dữ liệu xác nhận lịch sử vẫn giữ nguyên và không dừng cảnh báo đang chờ. |
| 5 | Nộp giải quyết đúng cảnh báo | PASS | Hai lượt cùng giờ. Sau lượt thứ nhất, lượt còn lại tiếp tục có trạng thái đến giờ. Lõi cũng thử nhu cầu bật đèn mô phỏng và ngắt kết nối. |
| 6 | Ghi đúng dấu Excel | PASS | Kiểm tra tệp XLSX tải từ ứng dụng. Cả hai mã lượt có dấu ✓ ở Month và Quarter. Kiểm tra lõi bao gồm khóa tệp, thử lại, sửa ngoài và tiến kỳ. |
| 7 | Chỉ số tổng quan | PASS | So số dòng drill-down với số bản ghi hoàn thành trong kỳ. Bộ dữ liệu kiểm thử riêng đối chiếu mẫu số đã đến giờ, đúng hạn, không có hạn, số quá hạn, phân vị, trùng khóa và mẫu rỗng. |
| 8 | Lịch tuần, tháng, quý | PASS | Kiểm tra số cột ngày thực, ba nhóm tháng, tháng 2 nhuận và tuần qua năm mới. Có tiêu đề cố định, cột định danh cố định, bộ lọc và chọn theo mã lượt. |
| 9 | Tạo và kích hoạt công việc | PASS | Tự động thêm công việc từ biểu mẫu demo và kiểm tra định nghĩa đã kích hoạt. Trên trạm mới, tạo PIN, thêm nhân viên, thiết lập ca và kích hoạt công việc đầu tiên ngay trong biểu mẫu. |
| 10 | Demo tương tác | PASS | Tạo hai thông báo thật bằng bộ lập lịch, nộp, tạm dừng/tiếp tục ghi Excel, khởi động lại và đặt lại riêng demo. |
| 11 | Ngôn ngữ | PARTIAL | Đã chuyển tiếng Việt, Anh, Trung, kiểm tra các trang chính và bộ lọc. Việc hiệu đính toàn bộ thuật ngữ tại chuyền và đối chiếu glyph trên Windows/macOS còn chờ. |
| 12 | Duy trì chức năng hiện có | PARTIAL | Đã chạy hồi quy lịch, Excel, SQLite, tệp, sao lưu, phục hồi và migration. Tự khởi động, giữ máy thức và khay Windows cần kiểm tra trên máy Windows. |
| 13 | Vận hành ngoại tuyến | PASS | Assets và runtime đóng gói cục bộ. Kiểm tra trình duyệt chạy trên loopback, lưu SQLite, nộp tệp và ghi workbook bằng bộ máy thật. |
| 14 | Lỗi đồng bộ và khôi phục | PASS | Khi tạm dừng Excel, bản nộp đã lưu và cờ chờ tồn tại. Sau khi tiếp tục ghi, hàng đợi được xử lý. Cũng đã thử khóa workbook bằng file handle ở tầng lõi. |
| 15 | Kiểm thử kịch bản chính | PARTIAL | Giao diện thực đã chạy bằng Chromium trên Linux. Đã cross-build các gói Windows x64, Mac Apple Silicon và Intel. Khởi chạy native trên hai hệ điều hành đích, Safari/Retina, âm thanh qua loa thật và đèn LTD-1101J vật lý chưa được thử. |

## Chạy lại

Từ thư mục gốc, dùng .NET SDK trong global.json. Hai kiểm tra Python của migration dùng openpyxl. Kiểm tra giao diện dùng thêm Playwright Python và Chromium.

```sh
dotnet restore PTCC.slnx --locked-mode
dotnet build PTCC.slnx -c Release --no-restore
dotnet run --project tests/PTCC.Checks -c Release --no-build -- . --soak
python3 -m unittest discover -s tests
python3 tests/desktop_ui.py --screenshots out/review
```

Có thể truyền đường dẫn qua `--dotnet` và `--chromium`. Kiểm tra giao diện tự tạo thư mục dữ liệu tạm. Tại lần đo trên Linux, bài thử lõi 60,6 giây hoàn thành 60 vòng với 30 lượt, working set 126,4–130,2 MiB, CPU 1,89 giây. Phép đo này chỉ bao quát vòng kiểm thử lõi. Tải sản xuất kéo dài và quy mô hàng trăm định nghĩa cần đo tại trạm.

## Ảnh giao diện thật

[Tổng quan tối](screenshots/01-overview-dark.png) · [Tổng quan sáng](screenshots/02-overview-light.png) · [Hôm nay](screenshots/03-today.png) · [Cảnh báo](screenshots/04-active-alert.png) · [Nộp tệp](screenshots/05-submission.png)

[Tuần](screenshots/06-week.png) · [Tháng](screenshots/07-month.png) · [Quý](screenshots/08-quarter.png) · [Quản lý công việc](screenshots/09-tasks.png) · [Lịch sử](screenshots/10-history.png) · [Cài đặt](screenshots/11-settings.png) · [Demo](screenshots/12-demo.png) · [Tổng quan 1920 × 1080](screenshots/13-overview-1920.png)
