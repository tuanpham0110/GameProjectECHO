# Project ECHO · Rà soát bàn giao ngày 14/12/2026

**Phạm vi có thể nghiệm thu là bản Office trên Windows x64. Chưa đủ cơ sở nghiệm thu toàn bộ chiến dịch.** Cần duyệt hình ảnh trong game và xử lý các mục liên quan đến FBX trước khi ký nhận chất lượng hình ảnh.

> Báo cáo này ghi kết quả của lần kiểm tra đầu. Xem [bản RC tiếp theo](OFFICE_RC_REVIEW.md) cho cập nhật về rig, vật thể ngoài sàn, giao diện, vật phẩm và kết quả kiểm thử mới.

## Căn cứ

- Dùng Unity 6000.3.29f1 trên bản sao từ `Assets`, `Packages` và `ProjectSettings`. Đối chiếu mã, prefab, controller, thông số lưu trong asset và cảnh Office. Kiểm tra tự động bao phủ cả cảnh Sandbox.
- Rà soát tĩnh 72 tệp C# của dự án, gồm 52 tệp runtime, 12 tệp Editor và 8 tệp test. Đọc kỹ các luồng bị thay đổi, nhiệm vụ, tiến trình, thao tác và giao diện liên quan. Không có GUID trùng trong 322 tệp meta đã quét. Các GUID bên ngoài trong YAML của scene, prefab, controller, mask, vật liệu và asset đã tìm thấy trong package. Kết quả này không kiểm tra từng fileID hoặc từng đường dẫn nạp lúc chạy.
- Đã đối chiếu nội dung liên quan trong GDD 99 trang, UI Design Full 152 trang, UI 39 trang và [các quyết định của nhóm](IMPLEMENTATION_PLAN.md#5-cần-xác-nhận). Các PDF chỉ có trên máy, không theo dõi trong Git. Ưu tiên thông số đã chốt cho Office, dùng GDD cho luật và thông số, dùng mockup cho bố cục. Không coi số liệu minh họa trên mockup là dữ liệu của lượt chơi.
- SHA-256 của 17 FBX trong `Docs/Design` trùng theo từng cặp với 17 FBX trong `Assets`. Không ghi lại FBX, cảnh, dữ liệu NavMesh hoặc ánh sáng đã bake.

## Phát hiện cần chuyển nhóm dựng hình

| Mức | Vị trí và bằng chứng | Cách xử lý và điều kiện nghiệm thu |
| --- | --- | --- |
| Cao | `TAY_Rig_Idle.fbx`, mesh `Cube.012`. Unity báo 446/7.435 điểm gốc không có trọng số và tự gán vào xương số 0 (Hips). Đọc trực tiếp hai FBX xác nhận Walk có đủ 7.435. | Art sửa trên bản sao rig, kiểm tra cẳng tay trái và đùi trái khi chạy, cúi, nhặt. Xuất lại, kiểm tra hết cảnh báo và xem chuyển động ở các góc camera. Chưa xác nhận mức biến dạng bằng mắt. |
| Vừa | `Cube.006` ở (10,11 / 1,19 / 29,16), `Wall.046` ở (−9,02 / 2,30 / 14,03). Mép sàn phía bắc ở z ≈ 9,64. Hai đối tượng có trong cả prefab collision. | Xác nhận mục đích với người dựng. Nếu loại bỏ, dựng lại collision, kiểm tra cửa, NavMesh, phản xạ và ánh sáng. Không tự di chuyển vật thể vào khu vực chơi. |
| Vừa | `Cooling_Blade.002/.003/.004/.007` có đỉnh thật xuống 13,5–21,3 cm dưới y = 0. `TechnicalPlant_Leaf.003` đến `.008` xuống 18,2–21,6 cm. | Kiểm tra cùng chậu và cụm máy trong Blender. Khoảng 60–74 cm là đáy hộp bao theo trục thế giới, không phải độ sâu của bề mặt mesh. Nâng nguyên cụm theo hộp bao có thể làm các chi tiết nổi. |

[Bảng trọng số tham khảo cho 446 điểm](../../Assets/_ProjectECHO/Editor/TAY_Cube012_Walk_weights.csv) lấy từ `TAY_Walk.fbx`. Tọa độ cục bộ của cả 7.435 điểm trùng theo chỉ số trong hai FBX, 446 điểm cần kiểm tra có tọa độ duy nhất. Trong 446 điểm, xương có trọng số lớn nhất là LeftForeArm ở 393 điểm, LeftUpLeg ở 29 điểm và Hips ở 24 điểm. Tổng trọng số từng dòng sai khác 1 dưới 0,000001. Chỉ số bắt đầu từ 0 trong FBX gốc, có thể đổi khi nhập vào Blender hoặc khi Unity tách đỉnh theo UV. Đối chiếu theo tọa độ gốc và hệ trục trước khi chuyển. Các điểm đã có trọng số cũng khác nhau giữa hai bản, không chép toàn bộ skin.

## Hoạt ảnh đã sửa và đo lại

### Hunter

- Trước đây `ProwlIdle` lặp cả thao tác từ đứng sang cúi và `Prowl` dùng đoạn Săn mồi gồm cả chuyển tư thế. Có gián đoạn thật. Số đo thay đổi theo tập xương, vị trí lấy mẫu và tỉ lệ model. AI chỉ chọn Prowl trong Ambush khi tốc độ đủ thấp, không phải mọi lần phục kích đều phát hết một vòng.
- `CharacterModels.cs`, `Hunter_Actions.fbx.meta`, `Hunter.controller` và `Hunter.prefab` đã đồng bộ. Dùng khung 31–67 của “Di chuyển cúi | Di chuyển” cho một chu kỳ bước, vận tốc clip sau scale khoảng 0,657 m/s thay cho 0,575. Khi đứng giữ phần cuối khung 13,95–14 của “Cúi” trong chu kỳ 2 giây. Đây là tư thế gần như tĩnh, chưa có clip thở riêng. Unity bỏ tư thế cuối khi cắt một khoảng dài bằng 0.
- Đã đo chênh lệch vị trí lớn nhất của các transform giữa đầu và sát cuối vòng đi khoảng 1 mm. Test Animator thật kiểm tra đứng, trộn 50% và đi, yêu cầu dưới 1 cm và tư thế thấp hơn đứng bình thường. Model cao khoảng 2,40 m trước khi nhân 0,85425, cao mục tiêu trong game 2,05 m. Walk/Run khoảng 0,488/1,691 m/s. Không đổi tốc độ AI.
- Đã chặn cập nhật tham số Animator khi tháo controller để dùng tư thế dự phòng. Trường hợp thử này từng sinh cảnh báo liên tục.

### TAY

13 avatar Humanoid hợp lệ với 34 xương được ánh xạ. Tốc độ bàn chân của Run, CrouchWalk và CrouchBack lần lượt khoảng 2,615 / 0,893 / 0,620 m/s. Đây là thông số clip để điều chỉnh nhịp, khác tốc độ điều khiển nhân vật.

Đo 101 mẫu mỗi trường hợp trên prefab với Animator và lớp hoạt ảnh đang dùng. Bảng ghi y nhỏ nhất của mesh sau `BakeMesh` tính bằng cm so với gốc nhân vật. Số âm nằm dưới mốc sàn, số dương nằm trên. Khi đo cử chỉ toàn thân giữ lớp cơ sở ở StandUp cuối clip sau chuỗi thử. Bài PlayMode cũng kiểm tra độ chênh với tư thế đứng. Kết quả không thay thế thử trên bậc, dốc, lúc chuyển trạng thái hoặc chạy chéo.

| Tư thế | Trước | Sau |
| --- | ---: | ---: |
| Đứng | −0,46 | −0,46 |
| Cúi đứng yên | −0,63 | −0,63 |
| Cúi tiến / lùi | +0,37 / +0,47 | +0,37 / +0,47 |
| Cúi trái / phải | −1,42 / +0,03 | −1,42 / +0,03 |
| Land | −0,41 | −0,41 |
| StandUp | −3,37 | −1,73 |
| PickLow | −1,89 | −0,68 |
| PickHigh | −1,42 | −1,42 |
| PlaceMine | −3,76 | −0,56 |

Không tái hiện độ lún 9–13 cm của bốn hướng cúi với controller, IK và độ bù hiện tại. Có pha cả mesh nhấc tới khoảng 9,3 cm khi tiến. Giữ nguyên độ nâng chung, chỉ bù riêng StandUp, PickLow và PlaceMine. Kiểm tra hồi quy bổ sung PlaceMine và kiểm tra có lúc chân chạm gần sàn để tránh sửa lún thành nổi.

GDD 4.1.9 trang 29–30 gọi các thời lượng là **đề xuất**. Cả hai lớp cử chỉ dùng độ dài clip chia thời lượng thay cho tốc độ cố định. PickLow 1,29 s, PickHigh 1,10 s, OpenDoor 1,25 s và PlaceMine 0,82 s đều về 0,8 s. Unlock lặp 1 s khi giữ, PushButton phát một lần 1,5 s khi bấm Relay hoặc cổng. Cho cử chỉ chạy tới cuối trước khi trộn ra nếu không bị gián đoạn. Thời gian thao tác gameplay và 20 s truyền dữ liệu giữ nguyên. PickLow phát nhanh 5,5 lần, cần xem độ tự nhiên. Chưa có vòng lặp UseRelay riêng trong suốt quá trình truyền như GDD đề xuất.

Giữ các take chưa dùng để nhóm Art tiếp tục duyệt. TAY_TurnLeft dài 8,3 s, không thể coi toàn bộ là cử chỉ xoay trái 0,5 s. Expose và Smash dùng chung “Hit dưới bàn”, khác chế độ lặp. Chưa có clip chuyên biệt cho một số động tác nấp, nằm, bị bắt, ném và lướt.

## Office và vật liệu

- Có 29 đèn trong FBX. `OfficeLighting` xử lý đèn riêng với màu tự sáng của bề mặt trong `OfficeLook`. Trong 66 vật liệu đối chiếu theo tên, 34 vật liệu thiếu emission được khôi phục. Các vật liệu vốn tự sáng giữ nguyên, kể cả `Pink luminous.004` phát cyan. Không thêm đèn thật. Màu neon hồng/cyan mất khi xuất được chọn theo tên và bảng màu có sẵn, cần Art duyệt cường độ. Ánh sáng gián tiếp và reflection probe chưa được bake lại.
- Loại “spill” khỏi cả mã tạo layout và asset thật vì không có mesh tương ứng. Cập nhật ghi chú cặp cửa Server Room West rộng khoảng 0,71 m mỗi cánh. Không đổi vị trí hay kích thước collider.
- Unity Run Validation đạt cả 77 tuyến đã kiểm tra, bao gồm từ điểm xuất phát đến dữ liệu, Relay và cổng, các waypoint Hunter và từ Relay tới cổng. Đây là kiểm tra đường đi trên NavMesh, chưa chứng minh mọi đường đi đều thoải mái khi có Hunter truy đuổi.

## Gameplay, tài liệu và giao diện

| Hạng mục | Đối chiếu và kết luận |
| --- | --- |
| Vòng chơi | Office là Arc 1, màn 03 theo Q19, thời gian 720 giây theo Q01. Sáu gói dữ liệu, Relay 20 giây trong vùng, rời vùng tạm dừng tiến độ, cổng phải mở và người chơi phải tới lối thoát. Bị bắt thường mất tối đa 2 gói, đồng hồ tiếp tục chạy. Giáp bảo vệ dữ liệu. Không đổi các luật này. |
| Hunter | Theo `Hunter_Office_Profile.asset`, 4 cấp có hệ số tốc độ 80/100/110/120%, góc nhìn 90/110/130/150°, tầm cơ bản 8 m, nghe 15 m từ cấp 3. Đèn pin nhân tầm nhìn 1,5 lần theo giá trị thử nghiệm Q08. Với 6 gói, các mốc cấp là 0–1, 2–4, 5 và 6. Các bán kính, thời gian chờ và cách áp hệ số tốc độ chưa chốt hết ở Q04, Q08–Q10. |
| Kỹ năng | GDD 4.1.7 trang 27–28 khớp thông số trong TAY_Tuning và phần hiển thị. Dash 3→5 m, hồi 40→30 s. Burst Sprint 4→8 s, hồi 25→20 s. Hunter Sensor 15→20 m trong 5→10 s, hồi 30→20 s, cập nhật mỗi giây. Hệ số Bứt tốc 1,45 vẫn là giá trị thử nghiệm. |
| Tiến trình | GDD 6.8.4 trang 93 mở Bứt tốc sau màn đầu Arc 1, Tốc biến từ Arc 2, Cảm biến từ Arc 3. Hồ sơ mới tại Office chỉ có Bứt tốc. Q23 cần 12/15 sao để mở Arc 2, trong khi Office chỉ có thể cho 3 sao. Không thể mở toàn chiến dịch ở bản hiện tại. Không tự mở khóa kỹ năng để giống hình minh họa. |
| Kết quả và lưu | GDD 6.8.7 trang 94 và Q20 dùng 30% thời gian còn lại, bị bắt tối đa 2 lần cho 2 sao và 50%, không bị bắt cho 3 sao. Mockup Full trang 27 dùng 20%/40%. Dùng GDD cho mã tính và UI. Xu bằng 100 cộng giây còn lại làm tròn xuống. Mua một bậc 400 xu theo Q22. Nút Tiếp tục trở lại chuẩn bị vì chưa có màn tiếp theo. |
| Sảnh, Arc và chuẩn bị | Đối chiếu Full trang 6, 20, 24. Bố cục chính tương ứng, tên game, hồ sơ khách, số màn, kỹ năng khóa và chỉ số lấy theo dự án. Mockup ghi HUNTER, MÀN 02 và ví dụ Dash 6→8 m. Game dùng PROJECT ECHO, MÀN 03 và Dash 3→5 m. Đổi hướng dẫn để nói rõ chỉ chọn kỹ năng đã mở. |
| Cửa hàng, túi đồ, cài đặt | Đối chiếu Full trang 12, 29–32, 53, 62, 81 và UI trang 15–26. Nút nâng cấp khi thiếu xu có chữ tối trên nền xám, đã chỉnh riêng màu nhãn. Bổ sung tác dụng của Esc và tách hướng dẫn thành hai dòng. Điều khiển thực có thêm 1–4 chọn vật phẩm, Q sử dụng. Bàn phím cố định. Tài khoản trực tuyến, diễn đàn, hòm thư và mua trang phục ngoài phạm vi Q24–25. |
| HUD, tạm dừng | Đối chiếu Full trang 9–10, 26 và UI trang 27–32. Góc trái theo số gói thật /6, đồng hồ ở giữa, minimap góc phải, kỹ năng bên trái và vật phẩm bên phải. Mockup /8 và 03:31 là ví dụ. Game có thêm dòng hướng dẫn theo chặng, nhãn đèn pin và 4 ô chọn vật phẩm. Hình ảnh, chữ và bố cục không trùng từng pixel. |
| Nội dung còn tạm | Sáu gói dữ liệu dùng chung hình hologram, năm loại và nội dung nhật ký tạm. Âm thanh tổng hợp, hiệu ứng nhặt đồ tạm, thiếu tranh Arc 5 và ảnh Access Key. Các mục này cần Art/Audio/Design duyệt hoặc thay thế nếu nằm trong hợp đồng. |

## Kết quả xác minh bản cuối

| Kiểm tra | Kết quả |
| --- | --- |
| Unity EditMode | 113/113 đạt, gồm 27 bài layout, cửa, vật liệu và nhân vật, 48 bài nhiệm vụ và 38 bài hồi quy. Đủ 14 cửa và 26 cánh. Mỗi cánh cách mốc cửa dưới 0,41 m trên mặt phẳng XZ. |
| Unity PlayMode | 101/101 đạt, gồm 7 bài hoạt ảnh, 9 bài menu và 85 bài Office. Không bỏ qua bài nào. Các cảnh báo khi cố tình tháo controller Hunter và dùng controller TAY tối giản đã hết. Các test mô phỏng lỗi ghi hồ sơ, controller hỏng và cảnh thử thiếu AudioListener vẫn có thông báo trong XML. |
| Windows x64 | Build thành công. Kiểm tra CRC và so từng tệp trong ZIP với thư mục build, đủ 172 tệp phân phối, loại thư mục BurstDebugInformation_DoNotShip. Unity tự ghi lại thiết lập URP khi build trên bản sao, không đưa các thay đổi tự sinh đó vào repo. |
| Hình ảnh | 21 ảnh từ bản chạy cuối và 6 trang mockup được ghép trong `QA/UI-Office.html`. Đã xem các màn chính, cửa trước/sau mở, ánh sáng ở cổng và Relay. Không có ảnh màn thắng/thua trong lượt chụp, phần kết quả được đối chiếu bằng mã và test. |

Đo bằng `PerformanceProbe` với bản sao hồ sơ cục bộ, Windows, Direct3D 11, GTX 1650, i5-10300H, RAM 16 GB, 1920×1080, cấu hình PC và tắt vSync. Lượt khởi động ẩn trực tiếp ở 1920×1080 cho ảnh đen, không có số liệu GPU. Đã loại lượt đó. Lượt hợp lệ khởi động cửa sổ 1280×720 rồi game áp dụng 1920×1080 đã lưu, có cả ảnh và thời gian GPU.

- Khi tạm ngăn Hunter bắt để đo trọn tuyến, nhân vật đi qua 16/16 điểm trong 75 giây, trung bình 109 FPS, p95 12,4 ms. Có 2 khung trên 50 ms, khung dài nhất 73,8 ms.
- Với luật bắt giữ bật, 60 giây đạt trung bình 109 FPS, p95 11,3 ms, khung dài nhất 45,8 ms. Nhân vật tự động chỉ qua 2/8 điểm, bị bắt 10 lần. Phép thử cho sẵn dữ liệu và chạy theo tuyến, không đủ để kết luận về cân bằng độ khó hay khả năng hoàn thành từ đầu của người chơi.
- Unity báo giảm một nửa độ phân giải bóng đèn phụ để xếp 6 bản đồ bóng vào atlas 2048². Có dòng Curl 35 về kết nối bị đặt lại, không xác định được đích từ log. Bản chạy hoàn thành và thoát với mã 0. Chưa kiểm tra toàn bộ phần cứng, mức đồ họa, chuyển động liên tục và mọi tỷ lệ màn hình.

Tệp bàn giao thử nằm cục bộ ở `Builds/Review-2026-12-14` (Git bỏ qua). Giải nén toàn bộ `ProjectECHO-Office-Win64.zip` rồi chạy `ProjectECHO.exe`. SHA-256 của ZIP là `26816251543924f468dfd7875f8566d79c506608fc2cb80fea0df4495e761e1f`. Thư mục QA riêng gồm hai XML test, báo cáo NavMesh, hiệu năng và HTML đối chiếu. Không đưa ảnh mockup nội bộ vào gói game.

## Trước khi chuyển cho khách

1. Xác nhận phạm vi một màn. Nếu hợp đồng yêu cầu đủ 5 Arc, còn thiếu các màn, tiến trình liên màn, nội dung và thử nghiệm tương ứng.
2. Hoàn tất hai đầu việc FBX ở trên. Sau khi xuất lại, kiểm tra cả bản trong Docs và Assets, chạy lại test nhập model, kiểm cửa, bake lại khi hình học hoặc ánh sáng thay đổi.
3. Trên máy mục tiêu, chơi từ hồ sơ mới đến thắng và hết giờ. Thử chuyển cúi chéo, nhặt khi chạy, đặt bẫy, phục kích, nấp sau sofa, Pause, đổi độ phân giải và mở lại hồ sơ. Xem rõ các chi tiết neon, vùng tối, cảnh Hunter áp sát và chữ ở cỡ UI lớn nhất.
4. Xác nhận tên đơn vị phát hành và định danh Windows. `ProjectSettings.asset` còn `DefaultCompany`, `com.Unity-Technologies.com.unity.template.urp-blank` và phiên bản `0.1.0`. Chưa tự đổi vì có thể đổi nơi lưu hồ sơ và PlayerPrefs. Nếu đổi, cần kiểm thử chuyển dữ liệu cũ.
