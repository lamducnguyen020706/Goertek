# Hợp đồng Excel GTM 2.0

Thứ tự sheet hiển thị là Tasks, Month, Quarter. GTM xác định trường theo tiêu đề tiếng Việt và dùng mã ổn định để đối chiếu khi người dùng sắp xếp dòng. Mọi giờ trong Excel dùng múi giờ Việt Nam. SQLite lưu thời điểm sự kiện cùng độ lệch UTC và lưu ảnh chụp định nghĩa, ca và thời gian lịch của từng lượt. Khóa duy nhất nghiệp vụ gồm mã công việc, ngày làm việc và ca. Mã lượt là khóa ổn định dùng để nộp, nhận và sửa.

## Tasks

`tblTasks` có tiêu đề dòng 1. Trường A–O của nguồn 1.1/1.2 được giữ thứ tự. Định nghĩa chưa đủ ca và mã người phụ trách được đưa vào bản chuyển đổi ở trạng thái NO. Trạng thái gốc, nội dung đa dòng và các trường chưa rõ có trong bản gốc và provenance.

| Cột | Tiêu đề | Giá trị |
|---|---|---|
| A | Mã công việc | Văn bản, duy nhất |
| B | Tên công việc | Tên tiếng Việt hoặc tên gốc |
| C | Mô tả | Mô tả gốc |
| D | Bộ phận phụ trách | Bộ phận |
| E | Người phụ trách | Mã người được giao |
| F | Chu kỳ | D, W, M, Q, ONCE |
| G | Quy tắc lập lịch | Ngày trong tuần MON–SUN, DAY=n[,n], LAST_DAY, MONTH=q;DAY=n hoặc DATE=yyyy-MM-dd |
| H | Giờ thông báo | Giờ Excel |
| I | Hạn hoàn thành | Giờ Excel hoặc trống |
| J | Kết quả cần có | Đầu ra theo định nghĩa |
| K | Bắt buộc nộp tệp | YES bắt buộc, NO tùy chọn, trống cần cấu hình |
| L | Định dạng tệp | Đuôi tệp cách nhau bằng dấu phẩy |
| M | Mức ưu tiên | HIGH, NORMAL, LOW hoặc trống |
| N | Kích hoạt | YES, NO hoặc trống |
| O | Ghi chú | Ghi chú định nghĩa |
| P | Ca áp dụng | DAY, NIGHT, DAY,NIGHT |
| Q | Tên công việc (Trung) | Tên tiếng Trung |
| R | Mô tả (Trung) | Mô tả tiếng Trung |
| S | Kết quả cần có (Trung) | Đầu ra tiếng Trung |
| T | Nhắc lại sau (phút) | Số phút hoặc trống để dùng giá trị chung |
| U | Độ lệch ngày hạn | 0 hoặc 1 khi có hạn |

## Month và Quarter

`tblMonth` và `tblQuarter` dùng B1/B2 làm ngày đầu/cuối kỳ, tiêu đề ở dòng 4, dữ liệu từ dòng 5. Thứ tự A–T:

```text
Mã lượt | Ngày làm việc | Ca | Bắt đầu ca | Kết thúc ca | Mã công việc
Tên công việc | Người phụ trách được giao | Thời gian theo lịch | Hạn hoàn thành
Trạng thái | Kết quả | Người nhận | Thời điểm nhận | Người thực hiện | Người nộp
Thời điểm nộp | Ghi chú thực hiện | Tệp đã nộp | Phiên bản nộp
```

Ngày làm việc dùng ngày bắt đầu ca. Mỗi dòng có ca và phiên bản nộp riêng. Ngày và thời điểm được xuất kiểu số ngày Excel có định dạng hiển thị. Giá trị ○ là chờ nộp và ✓ là đã nộp. COMPLETED và NO_DATA đều là kết quả đã nộp. Cột tệp chứa đường dẫn tương đối, mỗi tệp một dòng. Tệp các phiên bản trước được giữ trong thư mục phiên bản riêng cùng tên, số byte và SHA-256 trong SQLite. Tuần hiển thị từ lịch sử SQLite, bắt đầu thứ Hai.

Khi qua kỳ, ứng dụng xét thời điểm cuối ca trên ngày làm việc cuối cùng và các lượt đã tạo. Mỗi sổ tiến kỳ riêng. Bản Excel trước khi tiến kỳ được giữ trong backups. Nộp muộn vẫn lưu trong SQLite và hiển thị trong sổ hiện hành nếu ngày làm việc thuộc kỳ đó.

## Nguồn demo

File người dùng cung cấp thuộc bố cục 1.2, có hai bảng dài và các phần slicer. Có 9 mã TEST-0001 đến TEST-0009, tám mã có YES trong nguồn. Bản demo gốc ở `demo/original/PTCC_MASTER.xlsx`. Bản chuyển đổi ở `demo/migrated/GTM_MASTER.xlsx`. Manifest giữ từng ô trạng thái có dữ liệu cùng tên sổ và dòng, kể cả cùng sự kiện xuất hiện trong hai sổ. Tổng cộng 168 dấu từ nguồn. Ca, người nộp và thời điểm không có trong nguồn vẫn để trống. Chế độ DEMO nhập các dấu này vào lịch sử SQLite. Năm mã TSK trong workbook sản xuất ban đầu được dựng từ mô tả trong đặc tả và đều chưa kích hoạt.

`demo/PTCC_TEST_FIXTURE.xlsx` là bộ thử độc lập có hai việc cùng giờ và một việc sau nửa đêm. Trong thư mục thử riêng, tạo ca 08–20 và hai mã DEMO01, DEMO02 trước khi chọn workbook này. Có thể dùng tệp TXT để thử nộp báo cáo không phát sinh, ghi chú người làm thay và đóng/mở Excel để thử đồng bộ.

## Cập nhật 0.2

SQLite user_version tăng từ 1 lên 2, giữ nguyên PIN, lịch sử và tệp nộp. JSON của lượt bổ sung AckMethod (STATION hoặc DECLARED_EMPLOYEE) và FirstAcknowledged. Xác nhận mới qua giao diện là hành động tại trạm, cột Người nhận để trống, thông tin cách ghi nhận nằm trong cột U mới của sổ. Các dấu nhận cũ tiếp tục giữ thông tin có sẵn. Bản sửa Excel chỉ mở rộng bản sao trước thay thế an toàn.

Tasks thêm ba cột tùy chọn V–X cho tên, mô tả và kết quả tiếng Anh. Workbook 21 cột vẫn đọc được; các trường mới được thêm khi có sửa định nghĩa. Bản ghi cũ trong SQLite dùng giá trị trống cho các bản dịch chưa có. Các lượt tương lai bị hủy được giữ trong bảng cancelled ngoài cohort phân tích.

Các cấu hình phân tích được lưu trong settings với tiền tố view:. Thời điểm bắt đầu chờ ghi có trong outbox_age; hàng đợi cũ chưa có thời điểm được hiển thị chưa xác định cho đến khi được ghi nhận lại.

## Cập nhật 0.3

Giữ SQLite user_version=2, các trường xác nhận cũ và ba sheet Tasks, Month, Quarter. Lượt nộp lần đầu tạo sự kiện hoàn thành, mã lần nộp dùng để xử lý yêu cầu gửi lại. Các dấu xác nhận lịch sử vẫn tra cứu được. Cảnh báo hiện tại được tính từ giờ hẹn và trạng thái nộp. Khi đổi máy hoặc nâng cấp, thoát GTM rồi chuyển nguyên workspace như hướng dẫn trong README.
