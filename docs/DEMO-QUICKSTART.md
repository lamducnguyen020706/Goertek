# Dùng thử GTM

Giải nén toàn bộ GTM-Demo-win-x64.zip vào một thư mục có quyền ghi. Chạy **Start Demo.cmd** hoặc **GTM.exe** trong gói demo. Lần đầu GTM tạo workspace DEMO gồm ba nhân viên DEMO01–DEMO03, 12 định nghĩa thử và hai công việc thông báo sau hai và năm phút. Có khoảng ba tuần lịch sử, ca ngày/đêm và tệp nộp thực tế. PIN quản lý thử nghiệm là **246810**. Nhãn DEMO luôn hiển thị ở thanh bên.

1. Chờ công việc thử đến giờ rồi nhấn **Đã nhận/Xác nhận** trực tiếp. Mở lượt và kiểm tra người được giao, ngày làm việc, ca.
2. Trong menu **Thử nghiệm**, mở thư mục tệp mẫu. Chọn báo cáo TXT, XLSX hoặc PDF, thêm vào lượt rồi **Nộp hoàn thành**. Mở workbook demo để tìm mã lượt và dấu ✓.
3. Thử **Người khác thực hiện**, chọn DEMO02 hoặc DEMO03, thêm lý do làm thay. Thử **Không phát sinh** kèm ghi chú và báo cáo nếu công việc yêu cầu tệp.
4. Chọn **Tạm dừng ghi Excel**, nộp một lần rồi đóng/mở ứng dụng. Chọn **Tiếp tục ghi Excel**, kiểm tra hàng đợi về 0 và tệp đã nộp vẫn còn. Có thể thử hai cảnh báo đồng thời qua menu.
5. Mở **Tổng quan**, chọn khoảng ngày và bấm thẻ số để xem danh sách đóng góp, xuất Excel/CSV. Trong **Cài đặt → Tùy chỉnh**, thử tiếng Việt, English, 简体中文 và hai giao diện.

Để thử ca đêm, thoát GTM rồi chạy **Start Night Demo.cmd**. Workspace DEMO-NIGHT dùng đồng hồ riêng bắt đầu lúc 01:58 và tiếp tục chạy theo thời gian thực; cửa sổ ghi SIMULATED TIME. Thoát và chạy Start Demo.cmd để trở lại workspace dùng giờ thật. Giờ Windows được giữ theo máy.

Tệp mẫu ở DEMO/samples, workbook ở DEMO/data/GTM_MASTER.xlsx, tệp đã nộp ở DEMO/attachments. Menu thử nghiệm có nút mở các thư mục. **Đặt lại demo và thoát** yêu cầu xác nhận; lần mở tiếp theo chuyển nguyên workspace cũ sang thư mục backup và tạo mới. Mọi lần mở thông thường giữ dữ liệu hiện có.

Đèn vật lý chưa có adapter điều khiển. Âm báo máy tính và trạng thái mô phỏng phục vụ thử phần mềm. Bản này được cross-build trên Linux; cần chạy nghiệm thu giao diện và DPI trên Windows.
