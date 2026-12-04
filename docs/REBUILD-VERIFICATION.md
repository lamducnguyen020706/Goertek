# Kiểm tra bản cập nhật GTM 0.2.0-preview

## Phạm vi hiện thực

Bản cập nhật giữ lõi lịch, tệp, SQLite và đồng bộ Excel. Có sáu đích điều hướng, Tổng quan riêng, nhận việc tại trạm, khai báo người thực hiện mặc định theo người được giao, chủ đề sáng/tối bằng ResourceDictionary và danh mục chuỗi vi/en/zh.

Trình soạn công việc rộng hơn, có vùng xem trước tự cập nhật, ẩn các điều khiển không liên quan tới chu kỳ, các nút chọn ngày tháng, tạo nhân viên tại chỗ, lưu nháp và nhân bản. Đã bỏ biến người trực toàn cục. Phân tích có bộ lọc, thẻ số, bảng theo ngày/ca/việc/người, danh sách đóng góp, xuất CSV/XLSX, so kỳ trước, lưu và tùy chỉnh chế độ xem.

Demo tự khởi tạo nhân viên, ca, công việc hoạt động, ba tuần dữ liệu thử và tệp nộp qua chính Station.Submit. Có báo động tương đối, hai báo đồng thời, tạm dừng/tiếp tục writer, mở thư mục và reset có giữ bản cũ. Night demo sử dụng đồng hồ tiến theo offset trong workspace riêng.

## Bằng chứng đã chạy

- .NET SDK 10.0.404 trên Linux x64. Build WPF và publish self-contained win-x64 thành công.
- 78 kiểm tra C# đạt, gồm các regression lịch/tệp/SQLite/Excel, nhận tại trạm, cohort, phân vị, khởi tạo demo lặp lại, tạm dừng writer, dữ liệu sản xuất không đổi và chuyển workspace demo có Unicode.
- Hai kiểm thử Python migration v1.1/v1.2 đạt. File demo gốc có slicer được giữ nguyên trong repo.
- Chạy lõi giám sát 60,5 giây, 60 chu kỳ, 30 lượt. Working set của cả tiến trình kiểm thử 131,7–137,9 MiB, CPU 1,80 giây. Đây là số đo trên Linux trước lần đóng gói cuối.
- Build còn cảnh báo WFO0003 về manifest DPI WPF trong dự án dùng WinForms cho khay hệ thống.

## Điều kiện nghiệm thu còn thiếu

Máy thực thi hiện tại chạy Linux. Chưa chạy ứng dụng trên Windows, chưa có ảnh chụp native hoặc xác nhận thao tác GUI, popup, DPI, khay hệ thống, giữ focus và màn hình tối. Chưa xác nhận độ tương phản hiệu dụng của mọi trạng thái. Các HTML/ảnh tham chiếu được nhắc trong đặc tả mới chưa có trong workspace.

Bản này tiếp tục dùng một số dialog Form và code-behind. Cài đặt có ngôn ngữ, theme và nhắc lại trực tiếp; các chức năng quản trị chuyên biệt mở dialog. Việc tách toàn bộ presentation sang view-model chuyên biệt vẫn chưa hoàn thành. Chưa nghiệm thu đổi ngôn ngữ trong lúc đang mở bản nháp. Việc giữ lựa chọn và vị trí cuộn sau cập nhật ma trận cần chạy thử trên Windows. Có danh mục chuỗi ba ngôn ngữ nhưng lỗi do hệ điều hành có thể còn dùng ngôn ngữ của hệ điều hành.

Bộ cấu hình cho phép thứ tự nhóm, ẩn/hiện và số thẻ mỗi hàng; chưa có kéo thả/resize panel. Những điểm này là công việc còn lại của directive, chưa được tính đạt.

LTD-1101J vẫn cần thông tin bộ điều khiển máy tính/relay/PLC và giao thức để có adapter vật lý. Hiện chỉ có âm thanh máy tính và mô phỏng phần mềm.

## Nghiệm thu Windows

Giải nén vào thư mục thử có dấu và khoảng trắng. Chạy Start Demo.cmd, ghi phiên bản Windows. Kiểm tra sáu màn hình, cả ba locale, Light/Dark/Follow Windows ở 1366×768 và 1920×1080, 100/125/150% DPI. Chụp watch, Tổng quan, matrix, trình sửa và form nộp, kể cả trạng thái thiếu cấu hình.

Thử nhận hai cảnh báo, nộp tệp TXT/XLSX/PDF, lỗi thiếu tệp, đổi người thực hiện, NO_DATA, khóa Excel thật và mở lại. Kiểm tra sửa bản nộp giữ các tệp cũ. Thử F11, tray, khởi chạy lần hai, nhập ghi chú lúc cảnh báo mới đến, chuyển thư mục sau thoát. Xác nhận việc cập nhật bằng thư mục mới rồi chuyển data/attachments/config giữ nguyên PIN, lịch sử và tệp.

## Sửa giao diện 0.2.1

Mục đang chọn và nút chính dùng cặp màu Accent/AccentInk. Danh sách thả xuống và ô ngày dùng khung WPF theo theme. Màn hình tiến độ dùng cả ký hiệu và màu cho từng trạng thái, có nút Hôm nay và mặc định hiển thị mọi ca. Trong Quản lý công việc, nút Thêm công việc mở trình soạn với Lưu nháp và Lưu và kích hoạt ở chân cửa sổ. Có nút Kích hoạt hoặc Tạm dừng khi chọn một công việc. Gói demo mở đúng workspace khi chạy trực tiếp GTM.exe nhờ tệp GTM.demo đi kèm.

Build Windows x64 được tạo trên Linux. Kiểm tra giao diện trực tiếp trên Windows vẫn còn chờ, bao gồm độ tương phản hiển thị, danh sách thả xuống, lịch và các thao tác kích hoạt.
