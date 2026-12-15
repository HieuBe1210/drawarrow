# Quảng cáo AdMob cho Arrow

Ad unit ID chỉ được lấy từ Firebase Remote Config, theo các khóa trong [mẫu cấu hình](ads-remote-config.template.json). Mỗi vị trí đọc đúng một khóa ID; ID trống hoặc chưa có cấu hình đã kích hoạt thì vị trí đó không tải quảng cáo trên thiết bị. Dùng điều kiện theo nền tảng trong Firebase để trả ID riêng cho Android và iOS. Các khóa chọn mạng `ads_aoa_type`, `ads_inter_type`, `ads_banner_type`, `ads_reward_type` dùng `1` cho AdMob. Giá trị `2` chọn MAX trong base, nhưng Arrow chưa tích hợp MAX nên không chạy các vị trí đó khi chọn `2`. `ads_banner_admob_type` chỉ chọn kích thước banner, không chọn mạng.

| Định dạng | Khóa ad unit ID duy nhất | Điều kiện hiển thị |
| --- | --- | --- |
| App Open | `ads_aoa_id_admob` | `ads_aoa_show` cho lần mở mới, `ads_aoa_resume_game` cho lần trở lại từ nền. Số lần mở được lưu trên máy và tăng khi khởi động mới. Hai vị trí dùng chung cooldown 10 giây mặc định. |
| Interstitial cuối màn | `ads_inter_id_admob` | `ads_inter_shown_on_level_end` bật khi người chơi bấm tiếp sau khi thắng. Tần suất tính từ `ads_inter_start_level`. |
| Interstitial ad break | `ads_inter_ad_break_id_admob` | Cần khoảng thời gian dương, dùng chung cooldown với interstitial cuối màn. Đặt `ads_inter_ad_break_time=0` để tắt ad break. |
| Banner | `ads_banner_id_admob` | `ads_banner_show` bật banner dưới màn hình. `ads_banner_admob_type=1` dùng Banner nhỏ (320×50 dp), `2` dùng Large Banner (320×100 dp, mặc định). `ads_banner_type=1` chọn AdMob. |
| Rewarded | `ads_reward_id_admob` | Nút nhận hint hoặc chơi tiếp sau khi thua. ID trống thì quảng cáo không khả dụng và không cấp thưởng. |
| MREC | `ads_mrec_id` | `ads_mrec_show` bật quảng cáo AdMob trong khoảng trống phía trên màn tải hoặc popup. Khóa ID này riêng với `ads_mrec_id_max` của base. |
| Native | `ads_native_id` | `ads_native_show` bật mẫu nhỏ có headline, icon và CTA; chỉ được thử nếu MREC tắt, tải lỗi hoặc vị trí thiếu chỗ. |
| Collapsible Banner | `ads_collapse_id_admob` | Dùng ID banner riêng, ở đáy màn hình. Chỉ yêu cầu ở lần đổi màn hoặc đóng popup đủ điều kiện sau khoảng thời gian cấu hình. Banner thường được khôi phục khi vị trí collapsible bị đóng hoặc tải lỗi. |

Cấu hình gồm 32 khóa của base và 4 khóa mở rộng của Arrow. Mặc định theo base: `ads_aoa_show`, `ads_aoa_resume_game`, `ads_inter_shown_on_level_end`, `ads_banner_show`, `ads_mrec_show`, `ads_collapse_show` đều là `true`; `ads_collapse_duration=0`. Các ad unit ID mặc định đều trống, nên bật công tắc vẫn chưa tải quảng cáo cho đến khi Firebase trả ID. Với các điều kiện theo level, game dùng level Classic hiện tại hoặc tiến độ Classic khi ở ngoài chế độ Classic.

Sáu khóa `ads_aoa_id_max`, `ads_inter_ad_break_id_max`, `ads_inter_id_max`, `ads_banner_id_max`, `ads_reward_id_max`, `ads_mrec_id_max` được giữ để tương thích schema của base. Arrow đọc và lưu các giá trị này nhưng không khởi tạo MAX SDK và không truyền ID MAX sang AdMob. Bốn khóa mở rộng vẫn được giữ: `ads_banner_admob_type=2`, `ads_mrec_id=""`, `ads_native_show=false`, `ads_native_id=""`. MREC dùng một ad unit loại Banner của AdMob.

App ID AdMob của từng nền tảng được khai báo trong `Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset` (menu Google Mobile Ads Settings). Ad unit ID được publish trong Firebase Remote Config. File template để trống toàn bộ ID, cả giá trị mặc định lẫn giá trị theo điều kiện iOS `admob_ios` (`device.os == 'ios'`); đây là chỗ điền ID đang dùng của từng nền tảng. Game không có ID thử nghiệm hardcode và không đổi sang ID khác khi thiếu ID của vị trí.

## Chuyển cấu hình Firebase hiện có

| Khóa hoặc điều kiện cũ | Khóa hoặc điều kiện mới | Cách chuyển |
| --- | --- | --- |
| `ads_aoa_resume_game_show` | `ads_aoa_resume_game` | Chuyển giá trị hiện tại và toàn bộ conditional values sang khóa mới. |
| `ads_collapse_id` | `ads_collapse_id_admob` | Chuyển ID hiện tại của từng nền tảng sang khóa mới. |
| Điều kiện mẫu `admob_ios_test` | `admob_ios` | Đổi tên điều kiện cùng tất cả tham chiếu trong conditional values; giữ biểu thức và ID đang dùng. |
| `ads_mrec_id` | Giữ `ads_mrec_id` | Đây là ID AdMob của Arrow; không chuyển sang `ads_mrec_id_max`. |

Runtime chỉ đọc các khóa mới, không có alias đọc lại `ads_aoa_resume_game_show` hay `ads_collapse_id`. Cần đưa giá trị sang khóa mới trước khi phát hành bản game dùng schema này. Nếu còn bản game cũ đang hoạt động, giữ các khóa cũ trên Firebase cùng giá trị phù hợp cho đến khi không còn cần hỗ trợ các bản đó.

Trước khi import, xuất hoặc lưu lại cấu hình đang publish. Ghép các khóa mới vào cấu hình đó, giữ nguyên các ID đã publish, điều kiện theo nền tảng và thứ tự ưu tiên của chúng, cùng mọi tham số khác của dự án. Không ghi đè ID đang dùng bằng chuỗi rỗng trong template. Các giá trị bật/tắt hoặc thời gian đã được đặt trên Firebase tiếp tục có hiệu lực; mặc định của base chỉ áp dụng khi không có remote value tương ứng. Kiểm tra giá trị sẽ trả cho Android và iOS trước khi publish. Sửa hai file tài liệu này không tự publish cấu hình Firebase.

Khi cửa hàng đã xác nhận hoặc khôi phục giao dịch No Ads, gọi `GameApp.SetNoAdsEntitlement(bool)`. Game lưu quyền này trên máy và chặn các định dạng tự động. Rewarded vẫn được yêu cầu khi người chơi chủ động bấm nút.

## Kiểm tra trong Unity Play Mode

Mỗi lần bấm Play hoặc khởi động app trên Android/iOS, Arrow yêu cầu Firebase Remote Config trên màn Loading với `FetchAsync(TimeSpan.Zero)` giống base. Game áp dụng cấu hình đã kích hoạt trước đó trước khi fetch, rồi kích hoạt và áp dụng bản mới khi fetch thành công. Nếu tải hoặc kích hoạt lỗi, game giữ cấu hình đã lưu hoặc giá trị mặc định. Màn Loading chờ cấu hình tối đa 8 giây trước khi tiếp tục nếu mạng phản hồi chậm; tác vụ tải vẫn có thể hoàn tất sau đó.

Console ghi `Firebase Remote Config ready` cùng trạng thái bật banner, trạng thái đã cấu hình ID và nguồn giá trị. `source=RemoteValue` nghĩa là tham số được đọc từ cấu hình Firebase đã kích hoạt.

Game View và Device Simulator đều hỗ trợ banner mô phỏng `AdMob banner · Local preview` trong Play Mode, kể cả khi Firebase chưa trả ID hoặc đang tắt banner. Tắt **Draw Arrow → Ads → Preview Banner When Disabled** để kiểm tra công tắc Firebase trong Editor. Trên Android và iOS, banner dùng công tắc `ads_banner_show` và ID từ Firebase.

Trong Play Mode, mở **Draw Arrow → Ads → Test All Formats** và chọn vị trí cần xem. Có hai nút App Open (mở game hoặc resume), hai nút Interstitial (cuối màn hoặc ad break), Rewarded, Banner, MREC, Native và Collapsible Banner. Các nút này chạy quảng cáo mô phỏng ngay, kể cả khi Firebase chưa bật vị trí đó. Với Rewarded, chọn hoàn thành hoặc đóng sớm để xem kết quả callback trong cửa sổ **Ads Test**. Với Collapsible Banner, bấm **Collapse** trong Game View hoặc Simulator để thu banner lại. Chọn **Return to Automatic Placements** để quay về cách chọn vị trí thông thường.
