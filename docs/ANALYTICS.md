# Chỉ số trong GTM 0.3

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
| ontime | Lượt nộp đầu tiên đúng hạn / lượt đã nộp có hạn hợp lệ |
| compliance | Lượt đúng hạn trong các nghĩa vụ có hạn đã qua / tổng các nghĩa vụ có hạn đã qua |
| attention | Lượt đến giờ còn chờ nộp |
| upcoming | Chưa nộp và chưa đến giờ |
| late | Lần nộp đầu tiên sau hạn đã chụp |
| nodata | Kết quả hiện hành là NO_DATA / tổng lượt đã nộp |
| substitute | Người thực hiện khác người được giao / tổng lượt đã nộp |
| anomaly | Có lần nộp trước thời gian lịch |
| Median/P90 nộp | Khoảng từ giờ lịch đến lần nộp đầu tiên |

Mẫu số bằng 0 hiển thị dấu —. Thời gian thiếu hoặc âm được loại khỏi tính phân vị. P90 dùng nội suy tuyến tính giữa các vị trí trong dãy đã sắp xếp. Khoảng thời gian nộp là thời gian trôi qua, chưa đo thời lượng lao động. Một lần sửa kết quả vẫn dùng thời gian lần nộp đầu tiên cho đánh giá đúng hạn.

Bấm trực tiếp thẻ KPI, người phụ trách trong bảng việc chờ, hoặc tên nhóm trong bảng phân tích để xem các lượt đóng góp và xuất CSV hoặc XLSX. Trong Cài đặt, công cụ quản trị Windows cho phép mở bố cục phân tích đã lưu trước đây.

So sánh mặc định dùng kỳ trước có cùng số ngày. Chênh lệch tỷ lệ được trình bày bằng điểm phần trăm. Khi phạm vi chứa hôm nay, thời điểm đánh giá kỳ trước lùi đúng số ngày của phạm vi, giữ cùng giờ địa phương để so phần thời gian đã trôi qua.

Bộ lọc phân tích dùng ngày làm việc của trạm. Ma trận vận hành hiển thị theo ngày hẹn thực tế. Với ca đêm, hộp chi tiết ghi cả giờ hẹn và ngày làm việc để đối chiếu Excel. Các dấu lịch sử thiếu thông tin ca hoặc người thực hiện được giữ riêng trong legacy và có thể tra cứu bằng công cụ quản trị Windows.
