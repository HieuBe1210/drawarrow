# Event và bảng xếp hạng

Star Race và các tab rank dùng dữ liệu Unity Leaderboards. Game không sinh đối thủ, chèn bot, điều chỉnh vị trí người chơi theo bot hoặc tạo bảng xếp hạng local khi mất kết nối.

- Arrow Gold dùng lại `star-race-weekly`. Mỗi lần thắng Classic cộng toàn bộ số mũi tên vàng của màn vào tổng tuần, kể cả chơi lại. Thua không cộng.
- Bảng giảm dần giữ điểm cao nhất. Game gửi 20.000 cộng tổng tuần khi tổng dương, để các lượt chơi mới đứng trên điểm sao cũ (tối đa 6.540 × 3). Game lọc điểm cũ và trừ 20.000 khi hiển thị. Client cũ và Dashboard có thể hiện số thô.
- Classic: `classic-all-time`, level cao nhất đã hoàn thành.
- Daily: `daily-fastest`, thời gian hoàn thành trong ngày.
- Streak: `daily-win-streak`, chuỗi Daily Win liên tục hiện tại; bằng số ngày thì người đạt mốc sớm hơn đứng trên.
- Các mode rank khác giữ leaderboard đang cấu hình.

Danh sách dùng người chơi thật từ server. Các bảng cũ và hiệu ứng thắng giữ rank server; Streak tính vị trí trong danh sách còn chuỗi hợp lệ sau khi lọc ngày hết hạn. Khi không có dữ liệu, UI báo chưa có điểm/lỗi kết nối; hiệu ứng thắng vẫn hiển thị sao và tiếp tục mà không tạo thứ hạng giả. Điểm đã kiếm được vẫn lưu local để đồng bộ qua luồng ranking khi kết nối lại. Giữ giới hạn chờ của UI; kết quả mạng đến muộn không khởi động lại hiệu ứng.

## Streak

Deploy `Assets/daily-win-streak.lb` vào cùng environment đang dùng: ID `daily-win-streak`, sort **Descending**, update **Latest**, không reset theo lịch. Không dùng Keep Best vì chuỗi hiện tại phải giảm về 0 khi bỏ lỡ một ngày. [Cấu hình leaderboard của Unity](https://docs.unity.com/en-us/leaderboards/configuration/unity-dashboard).

Mỗi mốc Daily Win lưu thời điểm đạt theo UTC; thắng lại cùng ngày, đổi tên, Refresh hoặc đồng bộ muộn không đổi thời điểm này. Save cũ không có giờ đạt mốc dùng thời điểm được nhận diện lần đầu, không đoán một giờ cũ để tạo ưu tiên. Bảng dùng cùng quy tắc ngày UTC với Daily Win: thắng hôm nay hoặc hôm qua vẫn hợp lệ, bỏ lỡ trọn một ngày thì hết chuỗi. Mốc vẫn được ghi offline và gửi lại khi mở/resume game, thắng Classic/Daily hoặc mở bảng.

Điểm online chứa số ngày ở phần nguyên, ưu tiên thời điểm ở phần thập phân; metadata giữ `streakDays`, `lastWinDate`, `streakReachedAtUtcTicks`, tên và avatar. UI chỉ hiển thị số ngày. Khi đọc top 100, app bỏ các entry hết hạn, đọc tiếp các trang để bù đủ người hợp lệ và lấy hết nhóm điểm bằng nhau ở ranh giới top 100 trước khi so thời điểm đầy đủ. Vì vậy người chơi offline lâu không giữ hạng cũ. Người có chuỗi hợp lệ ngoài danh sách hiển thị **Outside Top 100** thay vì dùng raw rank có tính các entry hết hạn. Nếu không đọc đủ dữ liệu trong giới hạn chờ thì hiện lỗi kết nối, không dựng bảng thiếu rồi gán rank.

Chạy **Draw Arrow → Validate Streak Rankings** để kiểm tra reset chuỗi, mốc thời gian, đồng hạng, dữ liệu cũ, metadata hết hạn và hiển thị rank. Kết quả ở `Verification/streak-rankings.json`. Thời điểm đạt mốc dùng đồng hồ UTC của thiết bị, cùng nguồn thời gian với Daily Win hiện tại; chưa phải cơ chế xác thực thành tích phía server.

## Thưởng tuần

`Assets/star-race-weekly.lb` cấu hình reset mỗi thứ Hai 00:00 UTC và `Archive: true`. Khi đối chiếu tuần, game chấp nhận thời điểm reset thực tế trong giờ đầu ngày thứ Hai UTC.

Khi mở/resume game, app tìm archive có thời điểm bắt đầu/kết thúc đúng tuần đã hoàn thành, đọc entry của chính tài khoản hiện tại và tính thưởng từ rank cuối cùng:

| Hạng | Hint |
| --- | --- |
| 1 | 5 |
| 2–3 | 4 |
| 4 | 3 |
| 5–10 | 2 |
| 11–100 | 1 |

Không có archive, không có entry hoặc không kết nối được thì chưa cấp thưởng; app thử lại ở lần mở/resume sau. Không suy ra hạng 1 từ việc chỉ có điểm của người chơi trên máy. Mỗi kết quả được lưu ngay khi nhận để không cấp lại. Các thưởng đã nhận trong save cũ được giữ nguyên; field cũ `botCupEntered` không còn được sử dụng. Thưởng mốc 10/25/50 sao không thay đổi.

## Kiểm tra

Chạy **Draw Arrow → Validate Star Race Cup** để kiểm tra điều kiện nhận thưởng, rank thật, archive, tuần không hợp lệ và chống nhận trùng. Kết quả ở `Verification/star-race-cup.json`.

Trên thiết bị kết nối Unity Services, kiểm tra Event và Classic chỉ có người chơi trên leaderboard; thắng Classic cập nhật sao tuần và hiệu ứng rank thật. Khi offline, không xuất hiện đối thủ hoặc thứ hạng giả. Kiểm tra nhận thưởng với archive thật đúng tuần và tài khoản; mở lại không cấp lần hai.

API tham khảo: [Đọc rank người chơi trong archive](https://docs.unity.com/en-us/leaderboards/tutorials/unity-sdk/get-player-score-version).
