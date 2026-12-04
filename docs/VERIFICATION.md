# Kết quả kiểm tra GTM

## Bản đã tạo

Build Release bằng .NET SDK 10.0.404 trên Linux x86-64. Đích xuất bản là win-x64, ứng dụng WPF, runtime .NET và Windows Desktop 10.0.15 đi kèm. Solution khôi phục thành công bằng lockfile. Build thành công, có một cảnh báo WFO0003 từ bộ phân tích WinForms về khai báo DPI trong manifest WPF. Chương trình dùng WinForms cho biểu tượng khay hệ thống. Chưa có Windows edition/build được chạy kiểm tra trực tiếp.

## Kết quả đã quan sát

- `dotnet run -c Release --project tests/PTCC.Checks -- .` hoàn thành 56 kiểm tra nghiệp vụ và hạ tầng. Bộ thử dùng thư mục tạm có dấu tiếng Việt và chữ Trung, SQLite thực, tệp thực và workbook thực. Đồng hồ thử nghiệm được cấp từ bên ngoài.
- Lịch kiểm tra gồm ba mẫu ca, biên bắt đầu/kết thúc, đêm qua nửa đêm, đổi kế hoạch ca, tháng nhuận, ngày cuối tháng, ngày không tồn tại, quy tắc tuần/quý/một lần và tuần giao năm. Hai việc cùng giờ có yêu cầu báo riêng. Nhắc lại dùng cùng mã lượt. Đồng hồ tiến nhiều ngày được đối chiếu với checkpoint.
- Kịch bản nộp kiểm tra tệp bắt buộc, đuôi tệp, ghi chú thay người, NO_DATA, chống lặp lần nộp, phiên bản sửa và giao việc lại. Sau khóa độc quyền workbook, lần khởi động lại đồng bộ thành công vào cả hai sổ, giữ mã người và tệp tương đối.
- Lỗi giả lập ở bước ghi bảng nộp sau khi hoàn tất thư mục tệp và ở bước xác nhận outbox sau thay workbook đều phục hồi được. Bộ thử còn đưa thư mục staging và phiên bản chưa commit vào trạng thái đứt quãng, mở lại trạm và kiểm tra bản sao phục hồi. Có kiểm tra xung đột với sửa trực tiếp trong Excel, dấu bảng, vùng cố định, chú thích, bộ lọc và data validation.
- Bộ thử kiểm tra việc bảo vệ thao tác quản lý, ngăn dùng lại mã lưu trữ, khôi phục bộ sao lưu kèm lịch sử tệp, hàng đợi, đổi thư mục tệp nộp và mô phỏng đèn ngắt kết nối.
- `python -m unittest discover -s tests` chạy đạt cả hai ca migration. Một ca dùng file demo v1.2 đã gửi, đối chiếu đủ 9 định nghĩa và 168 dấu theo nguồn. Ca thứ hai dùng matrix v1.1 tổng hợp với dấu ở Week, Month và Quarter. Bản sao gốc byte-for-byte của demo có SHA-256 `0531728490492b92e03f316ab778e530936179830d5812320f7814d0983c3002`. Slicer được giữ trong bản gốc.
- Trong phép chạy giám sát lõi 60,6 giây trên Linux, trạm có 30 lượt, thực hiện 60 chu kỳ đọc/đồng bộ và dùng 2,44 giây CPU. Working set của cả tiến trình kiểm thử nằm trong khoảng 95,3–109,8 MiB.

## Phạm vi cần nghiệm thu

Chạy bản ZIP trên đúng máy Windows x64 dự kiến sử dụng. Ghi phiên bản Windows, độ phân giải và tỷ lệ DPI. Thử mở sạch, chuyển đủ năm màn hình, ngôn ngữ và giao diện, chọn/kéo thả tệp, khóa workbook bằng Excel thực, thu vào khay, mở lần hai, F11, tự chạy sau đăng nhập và đánh thức sau khi ngủ. Thử công việc trùng giờ khi người khác đang chọn tệp. Cần chụp màn hình thực tế và đo phản hồi GUI. Nghiệm thu vận hành liên tục cần chạy qua ca ngày, ca đêm và khoảng thời gian gián đoạn trên máy thật.

Màn hình quản lý hỗ trợ sắp xếp, tìm kiếm và xem trước bằng nút. Trình soạn hiện nhập các ngày trong tháng bằng danh sách số. Một số giá trị cấu hình còn hiển thị mã nghiệp vụ. Chưa có số đo hoặc xác nhận trực quan cho toàn bộ tổ hợp ngôn ngữ, giao diện, thao tác bàn phím và DPI. Cấu hình nghiệp vụ nằm trong SQLite để sao lưu đồng bộ. Khôi phục tạo một thư mục đã kiểm tra riêng; người quản lý chọn thời điểm chuyển sang bản đó.

Hiện có âm thanh máy tính và mô phỏng nhu cầu bật/tắt đèn. Để nghiệm thu LTD-1101J thật cần nhận dạng bộ relay/PLC hoặc bộ điều khiển nối máy tính, kênh và tài liệu giao thức. Sau khi có thông tin này cần bổ sung adapter tương ứng và thử tại trạm, kể cả ngắt kết nối, hai cảnh báo đồng thời và tắt còi sau xác nhận cuối.
