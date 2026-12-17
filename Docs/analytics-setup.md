# Tracking Firebase

Theo yêu cầu, dùng event Firebase đã hỗ trợ và chỉ bổ sung phần còn thiếu trong `các tracking.txt`. Không triển khai tracking `ad_impression` riêng.

| Mục | Cách thu thập |
| --- | --- |
| `session_start` | Firebase Analytics tự thu thập. Không gửi thủ công. Giữ nguyên định nghĩa session, attribution và `ga_session_id` của SDK. |
| `session_end` | Code game gửi khi vào background, quit hoặc không có input quá 30 giây. Có `duration` (giây) và `session_id` lấy từ Firebase khi SDK cung cấp được. |
| `session_duration` | Không gửi vì đã chọn `session_end`, đúng điều kiện thay thế trong checklist. |
| `last_login_time` | Code game gửi event có `timestamp` Unix UTC (giây), đồng thời cập nhật user property `last_login_time`. Ghi nhận sau khi `GameApp.Awake` hoàn tất và mỗi lần trở lại foreground. |
| `user_engagement` | Firebase tự thu thập; không gửi thủ công. |
| `in_app_purchase` | Android dùng Firebase/Google Play. iOS StoreKit 2 gọi `LogAppleTransactionAsync` sau khi giao dịch được xác nhận; Firebase lấy dữ liệu giao dịch. Không gửi thêm event doanh thu trùng. |

## Session và thời gian hoạt động

`AnalyticsSession` đo một khoảng hoạt động bằng đồng hồ monotonic. Touch, phím/nút chuột đang giữ, di chuyển chuột và cuộn chuột làm mới mốc tương tác. Không có input quá 30 giây sẽ đóng khoảng đó; input tiếp theo bắt đầu khoảng mới. Mốc kết thúc được chặn ở thời điểm tương tác cuối + 30 giây, tránh tính thêm thời gian do frame bị treo. Background không được cộng vào `duration` của lần hoạt động tiếp theo.

`AppAnalytics` gửi tối đa một `session_end` cho mỗi khoảng hoạt động, kể cả khi idle, pause rồi quit liên tiếp. `last_login_time` chỉ cập nhật khi mở/resume app, không cập nhật khi chỉ tương tác lại sau idle.

Session của Firebase có timeout mặc định 30 phút; resume ngắn có thể tiếp tục cùng session. Vì dùng `session_start` tự động theo yêu cầu, nhiều `session_end` của game có thể cùng `session_id`. `duration` là thời gian của từng khoảng hoạt động, không phải tổng thời gian toàn bộ session GA4; có thể cộng theo ID để lấy tổng thời gian game ghi nhận. Không thay timeout Firebase, không tự tạo ID và không ghi đè attribution bằng `source=app`.

ID được lấy khi khoảng hoạt động còn mở hoặc ngay tại ranh giới kết thúc; callback giữ đúng khoảng ban đầu. Nếu Firebase chưa sẵn sàng hoặc không trả ID, event vẫn có `duration` và ghi warning về việc thiếu `session_id`. Không lấy ID của session mới để gán cho khoảng đã kết thúc. Event bị trì hoãn đến lần foreground sau có thể mang `ga_session_id` tự động khác với custom `session_id` đã lưu. Khi quit, game gửi dữ liệu đã có thay vì chờ callback ID.

Analytics chỉ bật phần code bổ sung trên Android/iOS, ngoài Editor và ngoài `ARROW_VIDEO_BUILD`. Code không ép bật collection/consent của SDK. Timestamp login được chụp lúc mở/resume, giữ nguyên nếu phải chờ Firebase khởi tạo. Event upload và trường hợp OS kill/crash vẫn phụ thuộc SDK/lifecycle nền tảng.

## Purchase và cấu hình ngoài code

- Firebase project cần liên kết GA4. Android cần liên kết ứng dụng Google Play để tự thu thập purchase.
- iOS hiện dùng Unity IAP 5.4.1, StoreKit 2. Chỉ transaction đã xuất hiện trong luồng pending mới của game rồi được xác nhận mới vào hàng đợi Firebase. ID chờ xác nhận được lưu trước `ConfirmPurchase` để khôi phục nếu app bị đóng giữa chừng; restore không liên quan không tạo event mới.
- ID đã log thành công và ID đang log được dùng để chống lặp. Queue được lưu bằng PlayerPrefs; lỗi hoặc tác vụ bị huỷ giữ lại transaction để thử lại lần tải store sau.
- Dữ liệu purchase theo schema Firebase (`product_id`, `product_name`, giá trị và tiền tệ từ store), không tự nhân bản thành event khác chỉ để đổi tên sang `item_id`/`item_name`. Giá trị giữ tiền tệ giao dịch; chọn USD trong báo cáo GA4 nếu cần báo cáo USD, không gắn nhãn USD cho giá tiền địa phương.
- `ad_impression` đã được bỏ khỏi phạm vi tracking cần làm. Callback `OnAdImpressionRecorded` có sẵn chỉ phục vụ layout/cooldown; SDK vẫn quản lý các event quảng cáo tự động.

## Kiểm tra

Chạy menu **Draw Arrow → Validate Analytics** hoặc `DrawArrow.Editor.AnalyticsValidation.Run` để kiểm tra logic idle, thời gian, resume và chống gửi trùng; kết quả ghi tại `Verification/analytics.json`.

Trên build thiết bị có bật Firebase DebugView:

1. Mở app: kiểm tra `session_start` do SDK và `last_login_time.timestamp`/user property, không có event start tự gửi thêm.
2. Có tương tác rồi chờ hơn 30 giây: có một `session_end`, `duration` tính bằng giây và `session_id` khớp ID Firebase đã lấy. Chờ tiếp không tạo thêm end. Tương tác lại bắt đầu khoảng mới nhưng không cập nhật login.
3. Background rồi resume: mỗi khoảng chỉ có một end, login cập nhật lúc resume; duration không cộng thời gian background. Pause rồi quit không gửi end trùng.
4. Đối chiếu `user_engagement` tự động. Theo tài liệu Firebase, điều kiện foreground ít nhất một giây khác mốc >10 giây nêu trong checklist.
5. Thử purchase bằng tài khoản/store test phù hợp, kiểm tra callback xác nhận và kết quả gọi Firebase; restore và callback lặp không tạo lần gọi mới. Kiểm tra lỗi/khởi động lại vẫn giữ transaction chờ gửi. Báo cáo doanh thu có thể lọc giao dịch sandbox/test nên không dùng báo cáo tổng hợp để khẳng định test chưa chạy.

Tham khảo: [Firebase automatic events](https://support.google.com/analytics/answer/9234069?hl=en), [GA4 sessions](https://support.google.com/analytics/answer/9191807?hl=en), [Firebase Unity IAP](https://firebase.google.com/docs/analytics/unity/measure-in-app-purchases).
