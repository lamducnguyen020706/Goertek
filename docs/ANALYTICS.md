# Chỉ số trong GTM 0.2

Cohort dùng ngày làm việc và bộ lọc ca, mã công việc, bộ phận, người được giao, người thực hiện. Mỗi mã lượt được đếm một lần. Lượt tương lai đã hủy nằm trong bảng cancelled và được loại khỏi nghĩa vụ hiện hành. Mã người được giao lấy từ ảnh chụp của lượt. Người thực hiện lấy từ bản nộp hiện hành. Nhóm theo người thực hiện có nhóm trống cho những lượt chưa có khai báo.

| Mã | Cách tính |
|---|---|
| planned | Tổng lượt trong cohort |
| started | Lượt có giờ theo lịch ≤ thời điểm đánh giá |
| submitted | Lượt đã đến giờ, có lần nộp hợp lệ đầu tiên ≤ thời điểm đánh giá |
| completion | submitted / started |
| period | submitted / planned |
| pending | started trừ submitted |
| overdue | Lượt chưa nộp, có hạn đã qua |
| ontime | Lượt nộp đầu tiên đúng hạn / mọi nghĩa vụ có hạn đã qua |
| attention | Số lượt đang yêu cầu nhận, gồm lần nhắc mới |
| upcoming | Chưa nộp và chưa đến giờ |
| late | Lần nộp đầu tiên sau hạn đã chụp |
| nodata | Kết quả hiện hành là NO_DATA / tổng lượt đã nộp |
| substitute | Người thực hiện khác người được giao / tổng lượt đã nộp |
| anomaly | Có lần nộp trước thời gian lịch |
| Median/P90 nhận | Khoảng từ giờ lịch đến lần nhận đầu tiên |
| Median/P90 nộp | Khoảng từ giờ lịch đến lần nộp đầu tiên |

Mẫu số bằng 0 hiển thị dấu —. Thời gian thiếu hoặc âm được loại khỏi tính phân vị. P90 dùng nội suy tuyến tính giữa các vị trí trong dãy đã sắp xếp. Khoảng thời gian nộp là thời gian trôi qua, chưa đo thời lượng lao động. Một lần sửa kết quả vẫn dùng thời gian lần nộp đầu tiên cho đánh giá đúng hạn.

Bấm **Xem lượt công việc** hoặc nhấp đúp dòng tổng hợp để xem các lượt đóng góp. Có xuất XLSX và CSV gồm mã ổn định, ngày ISO, thời gian nộp UTC, người và ghi chú. Lựa chọn các bộ lọc cùng thứ tự nhóm, hai/bốn thẻ mỗi hàng và bật/tắt bảng/chỉ số bổ sung có thể lưu theo tên.

So sánh mặc định dùng kỳ trước có cùng số ngày. Chênh lệch tỷ lệ được trình bày bằng điểm phần trăm. Khi phạm vi chứa hôm nay, thời điểm đánh giá kỳ trước lùi đúng số ngày của phạm vi, giữ cùng giờ địa phương để so phần thời gian đã trôi qua.

Lịch sử nhập chưa rõ ca/giờ giữ riêng trong legacy, vì vậy không tham gia cohort nghiệp vụ. Màn hình lịch sử xem được các dấu này. Tổng quan hiển thị số dấu lịch sử thiếu ca bị loại theo khoảng ngày và mã công việc. Các dấu này có thể xuất hiện ở cả Month/Quarter của nguồn, vì vậy được ghi nhãn là dấu nguồn.
