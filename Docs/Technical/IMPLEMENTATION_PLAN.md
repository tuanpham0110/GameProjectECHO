# PROJECT ECHO: Gap Analysis & Implementation Plan

- Ngày lập: 2026-12-03
- Nguồn chuẩn duy nhất: `Docs/Design/GDD - PROJECT ECHO.pdf` (99 trang). Mục được dẫn theo số mục trong GDD.
- Code đối chiếu: `Assets/_ProjectECHO` tại commit `b1580d4` (Runtime, Editor, Settings, Prefabs, Scenes, Tests).
- Nguyên tắc: mọi thông số lấy theo GDD. Chỗ GDD không ghi, hoặc ghi mâu thuẫn, được đưa vào mục **5. Cần xác nhận** và **không được tự quyết** khi code.

> Lưu ý quan trọng: code hiện tại có nhiều comment trích "Gameplay Specification", "GDD Draft 0.4", "báo cáo giữa kỳ". Các tài liệu đó **không còn trong Docs/Design**. Từ nay GDD mới là chuẩn; mọi giá trị chỉ có nguồn từ tài liệu cũ được đánh dấu bên dưới là *"nguồn cũ"* và cần xác nhận lại. **Cập nhật 2026-12-12:** comment trong Runtime/Editor đã đổi sang dẫn mục GDD (hoặc mã Qxx nếu còn mở).

Ký hiệu trạng thái: ✅ ĐÃ ĐÚNG GDD · 🔧 CẦN SỬA / CẬP NHẬT · 🆕 CHƯA CÓ · ❓ phụ thuộc mục Cần xác nhận (mã `Qxx`).

---

## 1. Tóm tắt

Cập nhật 2026-12-11: bảng và mục 2 đã đối chiếu lại với code hiện tại. Điểm đã sửa ghi ✅ kèm Phase hoặc commit; chỉ còn các câu hỏi ❓ ở mục 5.

| Nhóm | Kết luận |
|---|---|
| Vòng lặp lõi (thu thập → Relay → cổng, bị bắt, hết giờ) | Khớp GDD. Thời lượng màn 720 s (`Q01` chốt 2026-12-12). Còn ❓`Q15` thời gian bị bắt. |
| Hunter: 4 cấp, tốc độ, tầm nhìn, góc nhìn, nghe, bắt | Khớp bảng 4.3.5. EMP không ngăn bắt và không miễn choáng (đã chốt `Q06`, `Q07`). Còn ❓`Q04` mốc tốc độ khi đuổi. |
| Kỹ năng | Khớp GDD (Dash hồi 40 s). Có nâng cấp bằng xu (400 xu). Chọn kỹ năng là trang bị luôn, không có bước xác nhận (mockup tr. 14). Còn ❓`Q03` hệ số Burst. |
| Điều khiển | Khớp: chỉ Q dùng vật phẩm (`Q12`); menu dùng phím mũi tên, Enter, Esc. |
| Sao, Xu, nâng cấp, Arc/Level, mở khóa theo Arc | ✅ Có (Phase 2, 9, 10). Bản dựng mới có 1 Level (Office). |
| Tủ, ngăn kéo, hộp chứa vật phẩm; trạng thái Exit Gate; đèn trạng thái cửa khóa | ✅ Có (Phase 4, 5). |
| Phản hồi Hunter (nhiễu màn hình, nhịp tim theo cấp, âm cơ khí) | ✅ Có (Phase 6). Âm thanh vẫn là clip tổng hợp tạm. |
| Animation TAY (GDD 4.1.9: 30 clip) | (2026-12-03) Chỉ có 3 clip FBX. TAY hiện là mesh tĩnh + hoạt ảnh thủ tục. **Cập nhật 2026-12-11:** TAY có rig Humanoid, 13 FBX hoạt ảnh; clip còn thiếu xem mục 6.3. |
| FBX Hunter | (2026-12-03) File đầu tiên chứa cả rig TAY và nội thất văn phòng, không có Idle/Walk. **Cập nhật 2026-12-05:** dùng `Hunter_Locomotion.fbx` + `Hunter_Actions.fbx` (mục 6.1). |
| Các chương GDD còn trống: 3 (AI), 4.6.2–4.6.5, 4.7 (Audio), 4.8 (VFX), 7 (Menu/UI) | Giữ nguyên hiện trạng code; cần GDD bổ sung. UI theo mockup `UI.pdf` (mục 2.11, 6). |

---

## 2. Đối chiếu theo hệ thống

### 2.1. Vòng lặp lõi, điều kiện thắng/thua (GDD II.1, 2.8, 6.3)

✅ **ĐÃ ĐÚNG GDD**
- Phải thu đủ 100% vật phẩm mới nạp Relay, nạp một lần, không nạp từng đợt: `MissionManager.BeginRelay`, `GameManager.BeginRelay`.
- Thắng khi đã truyền xong và TAY qua cổng trước khi hết giờ: `GameManager.TryExit`, tự thoát khi vào `ExitGate.passage`.
- Hết giờ thì thua, giữ tiến trình mở khóa: `GameManager.Step` → `GameState.Failed`; `SaveProfile.unlocked` không bị xóa.
- Bị bắt không thua ngay. Mất ngẫu nhiên 2 vật phẩm (còn dưới 2 thì mất hết), về điểm xuất phát, đồng hồ vẫn chạy, vật phẩm mất xuất hiện lại chỗ cũ, Hunter tính lại cấp: `MissionManager.ApplyCapture`, `LevelManager.SyncWorld`, `Office_Level01_Rules.escalation = VersusValidData`.
- Bị bắt khi đang truyền thì hủy truyền. Bị bắt sau khi đã truyền xong thì 2 gói bị đánh dấu lỗi và cổng đóng lại (4.3.8, 6.3.3): `invalidateCompletedRelay = true`.
- Có Giáp: không mất vật phẩm, không tính lần bị bắt, vẫn về điểm xuất phát, Relay đang truyền vẫn bị hủy (2.5.5 TH1, 6.3.3): `GameManager.TryCapture` (`armorSaves`).
- Đồng hồ chạy tiếp khi bị bắt và khi Relay truyền (2.8.3): `GameManager.Step`.
- Mỗi Level có đúng 1 Hunter (6.2.1).

🔧 **CẦN SỬA / CẬP NHẬT**
- ✅`Q01` Thời gian màn: chốt 2026-12-12 giữ `Office_Level01_Rules.asset` `timeLimit: 720` (12 phút), theo GDD 6.8.7 (Arc 1: 12–15 phút). Không dùng mốc "30 phút" của GDD 2.8.3.
- ❓`Q15` Thời lượng bị bắt: `captureSeconds 1.2` + `spawnProtection 1.5`. GDD 4.1.9 đề xuất clip `Captured` 2 s và `Respawn` 1 s.
- Trạng thái nhiệm vụ (6.3.2: Not Started / In Progress / Collection Completed / Data Uploading / Escape Available / Completed / Failed): hiện được ghép từ `GameState` và `MissionStage`, chưa có enum riêng. Đủ dùng cho gameplay. Chỉ cần thêm một ánh xạ rõ ràng nếu HUD hoặc Save cần (Phase 2).

🆕 **CHƯA CÓ**
- ~~Hiệu ứng "bắt đầu nhiệm vụ, thế giới ngưng đọng": âm nền đô thị tắt hoặc giảm (6.3.1 bước 1, 6.9.5).~~ ✅ Xong 2026-12-11 (`0ac47e8b`): `AudioFeedback.UpdateCity` phát âm nền ở sảnh/màn chuẩn bị, tắt dần khi nhiệm vụ bắt đầu. Clip hiện là placeholder tổng hợp (`CityPlaceholder`) khi chưa gán `cityAmbience`.
- Dân thường bất động (4.2.5) vẫn chưa có (thuộc level art).

### 2.2. Điều khiển và di chuyển TAY (GDD 2.2, 2.3.1, 4.1.5, 4.1.6)

✅ **ĐÃ ĐÚNG GDD**
- Phím: WASD, Shift chạy, Ctrl cúi, C nằm/ngồi, Space nhảy, E kỹ năng, F tương tác, T đèn pin, phím số chọn vật phẩm, Q dùng vật phẩm, ESC pause: `PlayerInput.cs`.
- Tiến 3,5 m/s, lùi 2,5 m/s: `TAY_Tuning.asset`.
- Nhảy cao 1,2 m, thời gian 0,8 s: `jumpHeight 1.2`, `gravity 15`, tức 2·√(2·1,2/15) = 0,8 s.
- Phạm vi tương tác chỗ nấp 1,5 m: `hideInteractionRange 1.5`.
- Không có Stamina, chạy không giới hạn (2.3.1).
- Không có cơ chế tiêu diệt Hunter (2.3.4).
- Camera TPS sau vai, xoay độc lập: `ThirdPersonCamera` + Cinemachine.

🔧 **CẦN SỬA / CẬP NHẬT**
- ~~`UseItem` gắn cả **G** và Q.~~ ✅ Đã bỏ G (`Q12` chốt chỉ Q): `PlayerInput.UseItem = "q"`.
- ❓`Q02` Các giá trị GDD không quy định: tốc độ ngang (`strafeSpeed 3.5`), tốc độ cúi (`crouchSpeed 1.7`, GDD chỉ ghi "thấp hơn thông thường, cần xác định"), tốc độ chạy Shift (`sprintSpeed 5`, GDD mới không ghi), `interactionRange 2.2`.
- ❓`Q11` Nằm/ngồi (C): code chỉ cho nằm/ngồi tại `HideSpot` tương đối, khớp 4.1.9 ("chủ yếu giữ nguyên vị trí… không cần bò tự do"). Nhưng 2.2.2 mô tả Prone là "nằm sát mặt đất để ẩn mình sau vật cản thấp", nghe như dùng tự do ở bất kỳ đâu.
- ✅ Menu: Enter xác nhận, phím mũi tên di chuyển lựa chọn, Esc đóng (2.2.3.1). Có test PlayMode `KeyboardArrowsEnterAndEscapeDriveTheLobby`.

### 2.3. Kỹ năng chuyên biệt (GDD 2.3.2–2.3.3, 4.1.7, 6.6, 6.8.4)

| Kỹ năng | Thông số GDD (thường / nâng cấp) | Code hiện tại | Trạng thái |
|---|---|---|---|
| Dash | Hiệu lực tức thời; **hồi 40 s / 30 s**; **3 m / 5 m** | `dashCooldown 40`, `dashDistance 3` | ✅ (Phase 1) |
| Burst Sprint | **Hiệu lực 4 s / 8 s; hồi 25 s / 20 s** | `burstDuration 4`, `burstCooldown 25`, `burstMultiplier 1.45` | ✅ (hệ số tốc độ ❓`Q03`) |
| Hunter Sensor | **5 s / 10 s; hồi 30 s / 20 s; 15 m / 20 m; cập nhật 1 s** | 5 / 30 / 15 / 1 | ✅ |

✅ Chỉ trang bị 1 kỹ năng mỗi lượt, chọn trước Level, không đổi giữa chừng, chỉ chọn kỹ năng đã mở: `GameManager.Select/StartRun`. Từ 2026-12-11 chọn kỹ năng là trang bị luôn, bỏ bước XÁC NHẬN (GDD 6.6.3 và mockup tr. 14 không có bước này); lần sau vào màn chuẩn bị tự chọn sẵn kỹ năng dùng gần nhất.
✅ Dash không xuyên tường hay cửa kín, chỉ vượt vật cản thấp: `PlayerController.TryDash`.
✅ Burst mở sau Level đầu tiên của Arc 1: Office (Level 3) coi như đã có Burst (`Campaign.EarnedBefore`), xem mục 6.3.
✅ Nâng cấp kỹ năng bằng xu (4.1.7): Phase 10, giá 400 xu, một bậc.
✅ Mở Dash từ Arc 2 và Sensor từ Arc 3 (6.8.4): `Campaign.UnlockCondition`, Phase 9. Arc 2–5 chưa có Level nên hiện chỉ mở được qua `playtestSkills`.

🆕 **CHƯA CÓ**
- Sensor hiển thị "trên bản đồ nhỏ" (4.1.7). ✅ `Q18` đóng 2026-12-12: HUD có minimap thật (`MinimapPlan` + `GameplayHud.UpdateMinimap`), Hunter hiện trên minimap khi Sensor bật.

### 2.4. Phát hiện và ẩn nấp (GDD 2.4, 4.3.6, 4.5.5)

✅ **ĐÃ ĐÚNG GDD**
- Nhìn thấy TAY là chuyển Chase ngay, không có thanh nghi ngờ (2.4.3): `reaction = 0` ở mọi cấp.
- Vật cản che tầm nhìn: `HunterPerception.HasSight` dùng Linecast.
- Đứng yên không phát tiếng động (4.3.6): bước chân chỉ phát khi có di chuyển.
- Chỗ nấp tuyệt đối: an toàn kể cả Lv4. Nếu bị thấy lúc vào thì bị lôi ra. Hunter canh bên ngoài nhưng không bắt xuyên tủ (2.4.2, 4.3.8): `PlayerController.HideWitnessed`, `IsSafelyHidden`.
- Chỗ nấp tương đối chỉ che tầm nhìn. Hunter có thể tới kiểm tra (4.5.5): `HunterBrain.CheckLongHide`.
- Đồng hồ vẫn chạy khi nấp.

🔧 **CẦN SỬA / CẬP NHẬT**
- ❓`Q09` Âm thanh: GDD 2.4.1.3 ghi "Chưa xác định", còn 4.3.6 nói Hunter nghe tiếng bước chân. Code đang dùng bán kính từ nguồn cũ: cúi 2 m, đi 6 m, chạy 13 m, nhảy 7 m, Dash 12 m, cửa 6 m, Stun 15 m (`PlayerTuning`). Ngoài ra còn `occludedHearing 0.55` và `signalUncertainty 1.25` (`HunterProfile`).
- ❓`Q10` Nấp tương đối "quá lâu" bị kiểm tra: code dùng `relativeHideCheckSeconds 30` (nguồn cũ). GDD 4.5.5 không ghi con số.

🆕 **CHƯA CÓ**
- ~~Phát hiện bằng ánh sáng (2.4.1.2): bật đèn pin làm Hunter dễ nhận ra TAY hơn.~~ 🔧 Đã làm 2026-12-11 (`e7d3af4e`): đèn bật thì tầm nhìn Hunter × `HunterProfile.lightSightMultiplier` (`HunterBrain.SightRange`). Hệ số **1,5 là số tạm**, GDD không cho số: ❓`Q08` chờ chốt sau khi chơi thử. Tín hiệu điện từ sau 20 s quét giữ nguyên.
- Tín hiệu "dấu vết môi trường" (2.4.1.4) ngoài Relay và Scanner. GDD không định nghĩa cụ thể, nên tạm không làm.

### 2.5. Hunter AI: cấp độ, trạng thái, tương tác (GDD 2.5.4, 2.7, 4.3.5–4.3.9)

Bảng thông số GDD 4.3.5, so với `Hunter_Office_Profile.asset`:

| Thông số | Lv1 | Lv2 | Lv3 | Lv4 | Code |
|---|---|---|---|---|---|
| Tiến độ kích hoạt | 0–30% | >30–70% | >70–99% | 100% hoặc đang truyền | ✅ `LevelRules.GetThreat` |
| Tốc độ truy đuổi (% tốc độ TAY) | 80% | 100% | 110% | 120% | ✅ tỷ lệ; ❓`Q04` mốc |
| Tầm nhìn | 8 m | 8 m | 8 m | 8 m | ✅ |
| Góc nhìn | 90° | 110° | 130° | 150° | ✅ |
| Bán kính nghe | Không | Không | 15 m | 15 m | ✅ |
| Phạm vi bắt | 1,5 m | 1,5 m | 1,5 m | 1,5 m | ✅ |

✅ **ĐÃ ĐÚNG GDD**
- 6 trạng thái Patrol / Investigate / Search / Chase / Ambush / Stunned-Recovery (2.4.3, 4.3.7): `HunterState`.
- Lv4: truy lùng gắt, gây áp lực ở Relay và cổng (Ambush): `HunterBrain.FollowRoute`, `Ambush`.
- Lv4 không tự khóa cửa hay đóng đường thoát (2.7.3): không có code khóa cửa.
- Bảng "Hunter xử lý môi trường" (4.3.9): cửa mở thì đi qua; cửa đóng thì dừng và mở sau 3 s (`OfficeDoor.hunterOpenDelay 3`); cửa khóa thì tìm đường khác (`NavMeshObstacle`); vật cản thấp thì vượt qua bằng off-mesh link; tủ kín đã khóa thì không mở được; chỗ nấp tương đối thì có thể kiểm tra; Relay thì tới gây áp lực.
- Stun: dừng 3–5 s (`stunSeconds 5`), sau đó +15% tốc độ trong 4 s (`enrageBonus 0.15`, `enrageSeconds 4`).
- EMP: giảm 50% tốc độ trong 8 s, khóa vượt vật cản (`empSlow 0.5`, `empSeconds 8`, `CanTraverse`).
- Smoke: mất tầm nhìn khi đường nhìn đi qua khói, dò tìm 3–4 s (`smokeConfuseSeconds 3.5`), vẫn nghe được.

🔧 **CẦN SỬA / CẬP NHẬT**
- ~~`TryCapture`: trong lúc EMP, Hunter không bắt được TAY.~~ ✅ Đã bỏ (`Q06` chốt EMP không ngăn bắt): `HunterBrain.TryCapture`.
- ~~`ApplyStun`: Hunter miễn choáng khi đang Recovery hoặc Enrage.~~ ✅ Đã bỏ (`Q07` chốt không miễn choáng): `HunterBrain.ApplyStun`.
- `HunterBrain.SpeedReference`: khi Chase dùng tốc độ chạy Shift của TAY (5 m/s) làm mốc, ngoài Chase dùng tốc độ đi (3,5 m/s). Lv4 khi đuổi đạt 6 m/s, nhanh hơn TAY chạy. GDD chỉ ghi "% tốc độ di chuyển của TAY". ❓`Q04`
- `HunterProfile.attackRange 3` ("vùng tấn công" 4.3.6): GDD có khái niệm nhưng không có số. ❓`Q04`
- Âm thanh tín hiệu Scanner (`scannerSignalRadius 15`) và tiếng ồn Relay (`relayNoiseRadius 15`): GDD chỉ nói "phát tín hiệu", không có bán kính. ❓`Q08`
- Scanner có hồi 2 s sau khi tắt và độ phơi nhiễm giảm dần 1 s/s (`scannerCooldown`, `scannerDecayRate`): đây là quyết định playtest, GDD không có. GDD chỉ nói "phát tín hiệu sau 20 s quét liên tục". ❓`Q08`

🆕 **CHƯA CÓ**
- Kỹ năng riêng của Hunter như **Glitch Dash** và leo trèo (4.3.9 bảng EMP nhắc tới "Glitch Dash"; chương 3.5 "Hunter Abilities" còn trống). ❓`Q16`
- Hunter Variants theo Arc (4.3.3–4.3.4): chỉ là định hướng, chưa có thông số. Hoãn tới khi GDD chi tiết.

### 2.6. Vật phẩm nhiệm vụ (GDD 2.5.2–2.5.3, 4.4.2–4.4.3, 6.5)

✅ **ĐÃ ĐÚNG GDD**
- 5 loại Research File / Memory Fragment / Clone ID / DNA Sample / Access Key: `MissionDataType`.
- Số lượng theo map (6–10/Level), Office 6: `requiredData 6`.
- Nhặt bằng F, biến mất khỏi môi trường, cập nhật HUD, kiểm tra tăng cấp Hunter: `DataPickup`, `GameManager.Collect`.
- Thu thập lại được sau khi mất.
- Phản hồi từ đèn pin quét (cyan): `DataPickup.SetScanned`.

🔧 **CẦN SỬA / CẬP NHẬT**
- ✅ 6 gói dữ liệu Office đã có `category` (đủ 5 loại), `loreTitle`, `logSnippet` (Phase 3, `Office_Level01_Layout.asset`). Nội dung vẫn là placeholder đánh số (❓`Q13`), chờ nhóm cung cấp (mục 6.3).
- ✅ "Viền sáng" khi ở gần (4.4.3): `DataPickup.SetNearby` (`NearGlow`), gọi từ `InteractionSystem`.
- ✅ Vật phẩm đặt **bên trong** tủ, ngăn kéo, hộp lưu trữ, chỉ nhặt được khi đã mở (4.4.3, 4.5.4): `ContainerInteractable`, Phase 4. Chuyển động mở/đóng là placeholder thủ tục cho tới khi có clip.

### 2.7. Vật phẩm hỗ trợ (GDD 2.6, 4.4.4, 6.5.4)

| Công cụ | GDD | Code | Trạng thái |
|---|---|---|---|
| Đèn pin quét (Item Scanner) | Mặc định, 1 cái, có sẵn mọi Level; tín hiệu sau 20 s quét liên tục | Luôn có, phím T, `scannerExposure 20` | ✅ (❓`Q14` 6.5.4 lại ghi "đã nhặt và đang chọn") |
| Stun Grenade | Ném, 3–5 s, sau đó Enrage +15% trong 4 s | `stunSeconds 5`, ném, `stunRadius 3.2` | ✅ (bán kính ❓`Q06`) |
| EMP Mine | Đặt trên sàn, Hunter đi vào vùng thì kích hoạt, 8 s, −50% tốc độ, khóa vượt vật cản đặc biệt | Có; `empRadius 2`; không ngăn bắt | ✅ (bán kính ❓`Q06`) |
| Smoke Bomb | Ném, che tầm nhìn, Hunter dò tìm 3–4 s, không vô hiệu thính giác | Có; `smokeRadius 3`, mây tồn tại `smokeSeconds 3.5` | ✅ (bán kính, thời gian mây ❓`Q06`) |
| Decoy | "Có thể chuyển hướng… nếu công cụ được giữ trong phiên bản cuối" | Có; Hunter tới phá trong 6 s (nguồn cũ) | ❓`Q06` |
| Giáp (Armor) | 4.4.4: **tự động khi thu thập**, bảo vệ 1 lần | Tự động dùng khi bị bắt | ✅ (❓`Q14` 6.5.4 ghi "đang chọn vật phẩm này") |

Tên hiển thị trong game (2026-12-11, `f0c0b6cd`): Đèn pin, Bẫy EMP, Bom choáng, Bom khói, Mồi nhử, Giáp (theo GDD 2.2.3.2, 4.4.4 và mockup Túi đồ tr. 16; "Mồi nhử" là tên đã chốt cho Decoy và giữ trong Túi đồ dù mockup không vẽ ô này). Trong code đèn pin vẫn tên là Scanner.

✅ Nhặt bao nhiêu dùng bấy nhiêu lần. Bị bắt không mất công cụ chưa dùng (2.6.4): `InventorySystem`.
✅ Vật phẩm hỗ trợ không tính vào tỷ lệ Hunter (4.4.4, 6.5.4).

### 2.8. Thiết bị tương tác (GDD 4.5)

| Đối tượng | GDD | Code | Trạng thái |
|---|---|---|---|
| Cửa thường | Mở/đóng bằng F; cản Hunter 3 s; va chạm thật; `Door_Open/Close` | `OfficeDoor`, cánh xoay thủ tục | ✅ |
| Cửa khóa | Trạng thái Khóa / Đang mở khóa / Đã mở khóa / Mở / Đóng; **giữ F**; thanh tiến độ, **âm thanh và đèn trạng thái**; thời gian do Level Design đặt; hủy thì làm lại | Giữ F, thanh tiến độ, hủy khi di chuyển, nhảy, Dash; `unlockSeconds 3`; `OfficeDoor.LockState`, đèn `statusLight`, âm mở khóa/hủy | ✅ (Phase 5) |
| Tủ đồ / Ngăn kéo / Hộp lưu trữ | Chứa vật phẩm; `Locker_Open/Close`, `Drawer_Open/Close`, `Container_Open/Close`; chỉ một số tủ cho trốn | `ContainerInteractable` mở/đóng bằng F, vật phẩm bên trong; `HideSpot` cho tủ trốn | ✅ (Phase 4; chuyển động placeholder) |
| Chỗ nấp | Tuyệt đối / tương đối (bảng 4.5.5) | `HideSpot.absolute`, `prone` | ✅ |
| Data Relay | 1 trạm; F; tiến độ 0–100%; **15–30 s**; Lv4; rời vùng thì tạm dừng và giữ tiến độ; quay lại thì tiếp tục; xong thì mở cổng | `relaySeconds 20`, `relayRadius 3` | ✅ (bán kính vùng ❓`Q06`) |
| Exit Gate | Trạng thái **Locked → Opening → Open → Extraction**; nhận diện nổi bật | `ExitGateState` Locked / Opening / Open / Extraction; tấm cổng hạ dần khi Opening | ✅ (Phase 5) |

### 2.9. Phản hồi cảnh báo, Audio, VFX (GDD 2.7.4, 4.3.9, 6.9.5)

✅ Màu cảnh báo đổi theo cấp, chỉ báo cấp trên HUD, banner và âm báo khi Hunter tăng cấp, Lockdown, thanh tiến độ Relay, hiệu ứng bắt giữ (fade), tiếng bước chân Hunter: `GameplayHud`, `AudioFeedback`.

✅ Phase 6 (`HunterFeedback`, `AudioFeedback`):
- Nhịp tim TAY tăng theo cả khoảng cách và cấp Hunter (0,7 × độ gần + 0,3 × cấp, 4.3.9).
- Nhiễu màn hình khi Hunter tiếp cận (4.3.9, 6.9.5).
- Nhiễu âm thanh khi Hunter đến gần, và âm cơ khí 3D của Hunter (4.3.9).
- Thông báo bị bắt có "mất 2 dữ liệu" và "Đồng hồ vẫn chạy." (6.9.5): `GameManager.TryCapture`.

Còn lại:
- Âm thanh hiện là placeholder tổng hợp lúc chạy. GDD 4.7 (Audio) và 4.8 (VFX) còn trống, nên không thay asset cho tới khi có thiết kế.

### 2.10. Tiến trình, phần thưởng, lưu (GDD 2.9, 4.4.5, 6.1, 6.8)

✅ Lưu Level đã hoàn thành, thời gian còn lại tốt nhất, kỹ năng đã mở, kỹ năng dùng gần nhất. Có `.bak` và xử lý lỗi ghi: `SaveSystem`.

✅ Đã có (Phase 2, 9, 10):
- **Đánh giá sao** (6.8.7). 1★: hoàn thành. 2★: thời gian còn lại ≥ 0,3 × tổng thời gian **và** bị bắt ≤ 2 lần. 3★: còn ≥ 0,5 × tổng thời gian **và** 0 lần bị bắt. Bắt có Giáp không tính. Lưu kết quả tốt nhất. Hết giờ thì không có sao. Chốt 2026-12-12 dùng ngưỡng 30 %/50 % của GDD, không dùng 20 %/40 % ở mockup UI.pdf tr. 34.
- **Xu** (4.4.5): mỗi lần hoàn thành nhận `100 + số giây còn lại`, làm tròn xuống (`Q05` chốt một phần).
- Cấu trúc **Game → Arc → Level** (6.1), màn Arc, mở Arc theo sao (≥ 3/4, đã chốt), mở Dash ở Arc 2 và Sensor ở Arc 3 (6.8.4).
- Save v3: xu, sao, nâng cấp, lore, có migrate từ v1/v2. "Item Inventory" và "Current Game Progress" (lưu giữa Level) GDD ghi "nếu hệ thống hỗ trợ": chưa làm, túi vật phẩm hỗ trợ làm mới mỗi lượt.
- Nâng cấp kỹ năng bằng xu (4.1.7), giá 400 xu.

Còn lại:
- Phần thưởng cốt truyện: xem tài liệu và lore sau nhiệm vụ (6.8.2). Đã có nhật ký bằng chứng trong Pause; nội dung vẫn là placeholder (❓`Q13`).

### 2.11. Menu và UI (GDD 7)

GDD chương 7 (7.1–7.9) chỉ có tiêu đề, chưa có nội dung. Từ 2026-12-05, bố cục và luồng màn hình theo mockup `UI.pdf` (mục 6): sảnh, Arc, chuẩn bị, Thông tin kỹ năng, Túi đồ, Cửa hàng, Cài đặt, HUD, Tạm dừng, Complete/Failed. Đối chiếu 2026-12-11: khớp mockup, trừ các ngoại lệ đã chốt ở mục 6.2. Từ 2026-12-12 có màn khởi động theo UI tr. 10 → 9 → 1 (logo studio, logo game, key art kèm thanh chuẩn bị giao diện; bấm phím/chuột để bỏ qua), ảnh render từ chính các trang mockup (`Resources/UI/Art/boot_*.jpg`).

---

## 3. Asset & Unity Editor

> **Ảnh chụp ngày 2026-12-03, không còn là hiện trạng.** Mục 3.1–3.2 ghi lại kết quả kiểm tra và đề xuất trước Phase 7–8. Hiện trạng: TAY có rig Humanoid với 13 FBX hoạt ảnh, Hunter dùng `Hunter_Locomotion.fbx` + `Hunter_Actions.fbx`, file `Hunter/Hunter.fbx` cũ đã xóa (mục 6.1, 7.2). Tên file FBX trong bảng dưới là tên lúc đó, khác tên hiện tại trong `Docs/Design/ANimation (fbx)`.

### 3.1. Kết quả kiểm tra FBX trong `Docs/Design` (đọc trực tiếp nội dung FBX nhị phân)

| File | Nội dung thực tế | Đánh giá |
|---|---|---|
| `TAY/TAY_Idle Standing.fbx` | FBX 7700; 22 mesh TAY (cùng bộ mesh với `mainChar-finalModel.fbx` hiện tại); rig Mixamo 41 xương (`mixamorig:*`); 1 clip `mixamo.com` | Dùng được. Làm **nguồn Avatar Humanoid**. |
| `TAY/TAY_Button Pushing.fbx` | Giống trên; 1 clip `mixamo.com` | Dùng được. ❓`Q17` ánh xạ sang `Interact` (0,8 s, không lặp) hay `UseRelay` (1,5 s, lặp). |
| `TAY/TAY_Open_closedoor.fbx` | FBX 7400; 22 mesh; rig Mixamo 48 xương, có node `Armature`; clip `Armature\|mixamo.com` | Dùng được, nhưng khác số xương nên phải cấu hình Avatar riêng hoặc copy Avatar. Ánh xạ `Door_Open/Close` / `Interact`. |
| `Hunter/Hunter.fbx` (7,6 MB) | 593 mesh, gồm **nội thất văn phòng** (ghế, tủ, điện thoại, màn hình…) và **mesh TAY** (`face.*`, `hair_*`); 2 rig: Hunter `metarig` (83 xương) và TAY `mixamorig` (48 xương); clip: `metarig\|Crouch Walk`, `metarig\|Crouch Walk Forward`, `metarig\|Jump_Scary_backup`, `metarig\|hit2`, `Main character\|hit2`. **Không có Idle/Walk.** | **Không thay được file Hunter hiện tại.** `Art/Characters/Hunter/Hunter.fbx` (đang dùng) có clip Idle/Walk mà `Hunter.controller` cần. Thay thẳng sẽ làm Hunter mất locomotion. ❓`Q17` |

TAY hiện tại (`Art/Characters/TAY/mainChar-finalModel.fbx`) là mesh tĩnh, không xương. `TayAvatar.cs` tạo chuyển động thủ tục (nhún, nghiêng, vung tay). GDD 4.1.9 cần 30 clip; mới có 3 (Idle, Button Pushing, Open/Close door). **Thiếu toàn bộ Walk, Run, Crouch và các clip còn lại.**

### 3.2. Cách đưa vào project (đề xuất)

```
Assets/_ProjectECHO/Art/Characters/
  TAY/
    mainChar-finalModel.fbx          (giữ, fallback mesh tĩnh)
    Rigged/TAY_Rig.fbx               (= TAY_Idle Standing.fbx, nguồn Avatar)
    Animations/TAY_ButtonPushing.fbx
    Animations/TAY_OpenCloseDoor.fbx
  Hunter/
    Hunter.fbx                       (giữ: Idle/Walk)
    Animations/Hunter_Extra.fbx      (chỉ sau khi artist xuất lại sạch, xem Q17)
Assets/_ProjectECHO/Generated/
  TAY.controller                     (mới)
  Hunter.controller                  (mở rộng, giữ GUID)
```

Import settings, viết thành `AssetPostprocessor` trong `Editor/CharacterModels.cs` để import lại được:
- TAY_Rig: Rig = **Humanoid**, Avatar = Create From This Model. Hai FBX animation còn lại: Humanoid, **Copy From Other Avatar** = TAY_Rig. Riêng Open_closedoor (48 xương) nếu copy Avatar báo lỗi mapping thì tạo Avatar riêng.
- Tắt Root Motion (CharacterController điều khiển vị trí). `Loop Time` theo bảng 4.1.9 (Idle lặp; Interact, Door không lặp).
- Materials: Use External / extract vào `Art/Characters/TAY/Materials`; tái dùng material TAY hiện có.
- Scale: `useFileScale = 1`, `globalScale = 1`, giống cấu hình FBX hiện tại.

Prefab, Animator, Scene:
- **TAY.controller**: Base Layer gồm Locomotion (Idle + các clip đi/chạy khi có) và Crouch; Action Layer (Avatar Mask phần thân trên) cho Interact, Door, UseRelay; trigger được gọi từ `InteractionSystem`/`OfficeDoor`/`DataRelay`. Tham số theo trạng thái nhân vật 4.1.8 (`Speed`, `Crouch`, `Hiding`, `Interact`, `Captured`…).
- **TAY.prefab**: thay `Visual` bằng model có xương + Animator. Thêm `TayAnimator.cs` mới, đọc trạng thái từ `PlayerController`. Chỉ chuyển khi đã có clip đi/chạy; nếu không, TAY sẽ trượt khi di chuyển. Trước đó giữ `TayAvatar` thủ tục làm fallback. ❓`Q17`
- **Hunter.controller**: giữ GUID (đã có `ConfigureHunterController` sửa tại chỗ). Thêm state `Stunned` (clip `hit2`?) và `Capture` (`Jump_Scary`?) khi được xác nhận.
- **Scene**: chạy `Tools/Project ECHO/Apply Character Models` rồi `Setup Gameplay` (dựng lại prefab và scene). Theo quy trình đã dùng, batch build và test chạy trên bản sao `D:\EchoVerify`, không chạy batch trên project đang mở Editor.

---

## 4. Roadmap

Mỗi Phase độc lập, có tiêu chí kiểm tra riêng. Phase có ❓ chỉ bắt đầu khi câu hỏi tương ứng đã được trả lời. Kiểm tra gồm: cập nhật test EditMode/PlayMode hiện có, compile `dotnet build`, chơi thử trong Editor theo checklist của Phase.

> Rủi ro môi trường: audit 2026-12-03 ghi Unity batch test bị chặn vì thiếu license headless (exit 198). Trước Phase 1 cần kích hoạt license, hoặc chạy test qua Test Runner trong Editor.

### Phase 0: Chốt thông số (không code)
- Đã chốt: Q01 (720 s), Q05 (một phần: làm tròn xuống), Q06 (một phần), Q07, Q12, Q13 (tạm: placeholder), Q17, Q18, Q19, Q20, Q22–Q25. Còn chờ: Q02–Q04, Q08–Q11, Q14–Q16, Q21, Q26.
- Trả lời các mục `Q01–Q20` ở phần 5.
- Kết quả: cập nhật file này (đánh dấu đã chốt) làm chuẩn cho các Phase sau.

### Phase 1: Đồng bộ thông số đã rõ trong GDD ✅ Xong 2026-12-03
- `dashCooldown` 18 → 40 (`PlayerTuning.cs`, `TAY_Tuning.asset`).
- Bỏ phím G, chỉ giữ Q (`PlayerInput.cs`), sửa chuỗi hướng dẫn (`PlayerEquipment`, `MissionGuide.Controls`, `GameplayHud`).
- Thông báo bị bắt thêm "đồng hồ vẫn chạy" (`GameManager.TryCapture`).
- Nếu `Q06`/`Q07` chốt theo GDD: bỏ chặn bắt khi EMP (`HunterBrain.TryCapture`), bỏ miễn choáng khi Enrage (`HunterBrain.ApplyStun`).
- Kiểm tra: test Dash cooldown = 40 s; test EMP không chặn capture; chơi thử Dash và Q.
- Kết quả: đã làm đủ 4 mục (Q06, Q07 chốt theo GDD; Q12 chỉ dùng Q). Unity 6000.3.29f1 batch trên `D:\EchoVerify`: EditMode 47/47, PlayMode 41/41 pass. Sửa kèm 2 test cũ chưa từng chạy được: `HunterControllerRepair…(True)` chưa khai báo log lỗi cố ý; `UnlockHoldIsCancelled…` không nhận phím khi Game View không có focus.

### Phase 2: Đánh giá sao, Xu, Save v2 ✅ Xong 2026-12-03
- `LevelResult` (thuần C#, dễ test): tính sao theo 6.8.7 và xu = 100 + giây còn lại.
- `SaveProfile` v2: `bestStars`, `coins`, đọc được hồ sơ v1 (migration).
- Màn Complete hiển thị sao, xu, số lần bị bắt, thời gian còn lại. Màn Failed hiển thị 0 sao.
- Kiểm tra: EditMode test các ngưỡng 0,3/0,5 và 0/≤2 lần bị bắt, Giáp không tính, đọc hồ sơ cũ; chơi thử 1 lượt thắng.
- Kết quả: `Runtime/LevelResult.cs` (ngưỡng ≥ có dung sai 1 ms vì 0,3f × 720 = 216,0000086 trong float), `SaveProfile` v2 (`bestStars`, `coins`; hồ sơ v1 → mỗi Level đã hoàn thành 1★, xu 0). Xu cộng **mỗi lần hoàn thành** (Q05 phần chơi lại chưa chốt). Màn Complete/Failed hiện ★, xu, số lần bị bắt, sao tốt nhất, tổng xu.

### Phase 3: Vật phẩm nhiệm vụ đủ thông tin (❓`Q13`) ✅ Xong 2026-12-03 (lore tạm)
- Thêm `category`, `loreTitle`, `logSnippet` vào `LevelLayout` và `Editor/LevelLayouts.cs`; gán cho 6 gói Office và Sandbox.
- Viền sáng khi ở gần (4.4.3).
- Kiểm tra: test layout có đủ 5 loại hợp lệ; nhật ký bằng chứng hiển thị đúng loại.
- Kết quả: `DataPoint` có `category`, `loreTitle`, `logSnippet`; 2 asset layout đã điền. Lore tạm = `"<tên GDD> #NN"` + `"[Lore tạm · chờ nội dung chính thức] <chức năng theo bảng 4.4.2>"` (tìm chuỗi này để thay). Viền sáng (emission) bật khi vật phẩm là mục tiêu F trong phạm vi tương tác, ưu tiên hơn tín hiệu quét.

### Phase 4: Tủ, ngăn kéo, hộp chứa (4.5.4) ✅ Xong 2026-12-03
- `ContainerInteractable` (Locker/Drawer/Container): trạng thái mở/đóng, F để mở, vật phẩm bên trong chỉ nhặt được khi đã mở; hoạt ảnh mở thủ tục cho tới khi có clip.
- Editor: đặt container trong layout, gắn DataPickup làm con.
- Kiểm tra: PlayMode test chưa mở thì không nhặt được, mở rồi thì nhặt được, Reset Run đóng lại.
- Kết quả: `Runtime/ContainerInteractable.cs` (Locker/Drawer/Container, hoạt ảnh thủ tục 0,35 s). Đang mở mà còn vật phẩm thì F ưu tiên nhặt. Layout: `DataPoint.container`, `containerYaw`; Setup Gameplay dựng vỏ placeholder. Mới đặt ở map Sandbox (gói 04 trong Hộp lưu trữ); Office chưa đặt vì cần Level Designer chọn chỗ không chồng nội thất. **Cập nhật 2026-12-12:** Office có 3 container (mục 7).

### Phase 5: Cửa khóa và Exit Gate đủ trạng thái (4.5.3, 4.5.7) ✅ Xong 2026-12-03
- Cửa khóa: đèn trạng thái (đỏ: khóa, vàng: đang mở khóa, xanh: đã mở), âm thanh mở khóa và hủy.
- Exit Gate: `Locked → Opening → Open → Extraction`; hoạt ảnh mở; chỉ thoát được khi `Open`.
- Kiểm tra: test chuyển trạng thái; bị bắt sau khi truyền xong thì cổng về `Locked`.
- Kết quả: `OfficeDoor.LockState` + `statusLight` (Setup Gameplay đặt đèn trên cửa có `locked`), âm mở khóa/hủy qua `MissionCue.DoorUnlocked/DoorUnlockCancelled`. `ExitGateState`; Opening chạy theo thời gian game, tấm cổng hạ dần; thoát khi Open, lúc thoát chuyển Extraction. Thời lượng Opening 1,5 s là placeholder (❓`Q21`).

### Phase 6: Phản hồi Hunter (2.7.4, 4.3.9, 6.9.5) ✅ Xong 2026-12-03
- Nhịp tim theo cấp Hunter (kết hợp với khoảng cách).
- Nhiễu màn hình (overlay HUD hoặc URP volume) và nhiễu âm khi Hunter tiếp cận.
- Âm cơ khí lặp của Hunter (placeholder cho tới khi có GDD 4.7).
- Kiểm tra: PlayMode test cường độ hiệu ứng tăng khi gần và khi tăng cấp; xem trong Editor.
- Kết quả: `Runtime/HunterFeedback.cs`: nhịp tim = 0,7 × độ gần + 0,3 × cấp (1→4); nhiễu = độ gần². `AudioFeedback`: nhiễu âm lặp, âm cơ khí lặp 3D trên Hunter (im khi choáng, cao độ tăng theo cấp). HUD: lớp nhiễu màn hình (tối đa 30% độ đậm). Tỷ lệ pha trộn là placeholder chờ GDD 4.7/4.8 (❓`Q21`).
- Test toàn bộ sau Phase 2–6 (Unity 6000.3.29f1 batch trên `D:\EchoVerify`): EditMode 65/65, PlayMode 51/51.

### Phase 7: TAY có xương và Animator (❓`Q17`) ✅ Xong 2026-12-05 (thiếu clip, xem mục 6)
- Import 3 FBX theo 3.2, `AssetPostprocessor`, `TAY.controller`, `TayAnimator.cs`.
- Gắn Idle, Interact/Door, UseRelay. Locomotion: dùng clip nếu có, không thì giữ prefab cũ (cờ chuyển).
- Kiểm tra: EditMode test Avatar hợp lệ Humanoid, controller có đủ state; chơi thử trong Editor (TAY đứng, mở cửa, bấm Relay).

### Phase 8: Hunter animation bổ sung (❓`Q17`) ✅ Xong 2026-12-05
- Sau khi có FBX Hunter sạch: thêm state Stunned và Capture vào `Hunter.controller` (giữ GUID); `HunterAvatar` dùng clip thay tư thế thủ tục.
- Kiểm tra: test controller giữ GUID và có các state; chơi thử Stun và bị bắt.

### Phase 9: Arc, Level, mở khóa kỹ năng theo Arc (6.1, 6.8.3–6.8.4) 🔧 Một phần 2026-12-05 (5 Arc + màn Arc; chỉ có 1 Level)
- ScriptableObject `ArcDefinition` (danh sách `LevelRules`, thứ tự, kỹ năng mở); mở tuyến tính Level, rồi Arc; Dash mở ở Arc 2, Sensor ở Arc 3.
- Màn chọn Level (UI tối thiểu, chờ GDD 7).
- Kiểm tra: EditMode test mở khóa tuyến tính và mở kỹ năng đúng mốc.

### Phase 10: Nâng cấp kỹ năng bằng xu (4.1.7) (❓`Q05`) ✅ Xong 2026-12-05 (giá 400 xu theo mockup)
- Bậc nâng cấp dùng bảng 4.1.7 (Dash 30 s / 5 m; Burst 8 s / 20 s; Sensor 10 s / 20 s / 20 m). Lưu trong hồ sơ. UI mua.
- Kiểm tra: test áp dụng đúng thông số nâng cấp, trừ xu, lưu và đọc lại.

### Phase 11: Phát hiện bằng ánh sáng, chuẩn hóa âm thanh (❓`Q08`, `Q09`) 🔧 Một phần 2026-12-11 (đèn: tầm nhìn ×1,5 tạm; bán kính tiếng động chưa chuẩn hóa)
- Đèn pin bật thì Hunter dễ nhận ra TAY hơn (theo số được chốt). Chuẩn hóa bán kính tiếng động.
- Kiểm tra: test tầm phát hiện khi đèn bật/tắt; test bán kính tiếng động.

---

## 5. Cần xác nhận

| Mã | Câu hỏi | Hiện trạng code | Nguồn trong GDD |
|---|---|---|---|
| Q01 | ✅ **Chốt 2026-12-12: 720 s (12 phút)**. Thời gian Level Office: **30 phút** hay **12–15 phút**? | 720 s | 2.8.3 ↔ 6.8.7 |
| Q02 | Tốc độ ngang, tốc độ cúi, tốc độ chạy Shift, phạm vi tương tác chung? | 3,5 / 1,7 / 5 m/s / 2,2 m | 4.1.5 ("Chưa xác định") |
| Q03 | Burst Sprint tăng tốc bao nhiêu %? | ×1,45 | 4.1.7 (không ghi) |
| Q04 | "% tốc độ TAY" của Hunter tính theo tốc độ **đi** (3,5) hay **chạy** (5)? Có tính riêng khi Chase không? Bán kính "vùng tấn công"? | Chase theo chạy, còn lại theo đi; attackRange 3 m | 4.3.5, 4.3.6 |
| Q05 | ✅ **Chốt một phần: xu = 100 + giây còn lại, làm tròn xuống** (phần còn lại vẫn chờ). Xu: làm tròn giây? Chơi lại có nhận xu nữa không? Giá và số bậc nâng cấp kỹ năng? Sao có dùng để mở Arc không (4.4.5 "tích lũy mở khóa Arc") hay chỉ cần hoàn thành Level (6.1.3)? Có lưu giữa Level không? | Chưa có | 4.4.5, 4.1.7, 6.1.3, 2.9.1 |
| Q06 | ✅ **Chốt: EMP không ngăn bắt** (phần còn lại vẫn chờ). EMP có làm Hunter **không bắt được** TAY không? Bán kính kích hoạt EMP, bán kính Stun, bán kính và thời gian tồn tại của khói, bán kính vùng Relay? **Decoy có giữ trong bản cuối không?** Nếu có: Hunter phản ứng bao lâu? | EMP chặn bắt; 2 m; 3,2 m; 3 m / 3,5 s; 3 m; Decoy 6 s | 4.3.9, 4.4.4, 4.5.6 |
| Q07 | ✅ **Chốt: không miễn choáng.** Hunter có **miễn choáng** khi đang Enrage hoặc Recovery không? | Đã bỏ miễn choáng | Không có trong GDD |
| Q08 | Đèn pin tăng khả năng bị phát hiện cụ thể thế nào (tầm nhìn +?, tín hiệu?)? Bán kính tín hiệu điện từ Scanner và tín hiệu Relay? Có giữ hồi 2 s và giảm dần phơi nhiễm của Scanner? | Đèn bật: tầm nhìn Hunter ×1,5 (tạm, từ 2026-12-11); tín hiệu 15 m sau 20 s; hồi 2 s; giảm 1 s/s; Relay 15 m | 2.4.1.2, 4.4.4 |
| Q09 | Bán kính tiếng động từng hành động (đi, chạy, cúi, nhảy, Dash, cửa, nổ)? | 6 / 13 / 2 / 7 / 12 / 6 / 15 m (nguồn cũ) | 2.4.1.3 "Chưa xác định" |
| Q10 | Nấp tương đối bao lâu thì Hunter tới kiểm tra? | 30 s | 4.5.5 (không có số) |
| Q11 | Nằm (C) tự do ở bất kỳ đâu, hay chỉ ở chỗ nấp được quy định? | Chỉ ở HideSpot | 2.2.2 ↔ 4.1.9 |
| Q12 | ✅ **Chốt: chỉ Q.** Bỏ hẳn phím G hay giữ làm phím phụ cho Q? | Chỉ Q | 2.2.3.2 |
| Q13 | ✅ **Tạm chốt: dùng loại + lore placeholder có cấu trúc** cho tới khi có lore chính thức (nội dung cuối vẫn chờ). Nội dung lore và loại (5 nhóm) cho 6 gói dữ liệu Office? | Chưa có | 4.4.2, 6.5.2 |
| Q14 | Giáp tự kích hoạt (4.4.4) hay phải đang chọn (6.5.4)? Đèn pin có sẵn (4.4.4) hay phải nhặt và chọn (6.5.4)? | Giáp tự động; đèn pin có sẵn, phím T | 4.4.4 ↔ 6.5.4 |
| Q15 | Thời gian khóa điều khiển khi bị bắt và khi hồi sinh: theo clip 2 s + 1 s? | 1,2 s + bảo vệ 1,5 s | 4.1.9 |
| Q16 | Hunter có kỹ năng riêng (Glitch Dash, leo trèo) ở Arc 1 không? Thông số? | Chưa có | 4.3.9, chương 3.5 (trống) |
| Q17 | ✅ **Đóng 2026-12-12** (Phase 7, 8 xong): Hunter dùng `Hunter_Locomotion.fbx` + `Hunter_Actions.fbx` (`jump_scary` → Capture, `hit2` → Stunned, đi cúi → Prowl); TAY có rig Humanoid và 13 FBX clip; Button Pushing → `PushButton` (Relay/cổng). File `Hunter/Hunter.fbx` cũ đã xóa. Clip TAY còn thiếu theo dõi ở Q26 và mục 6.3. Câu hỏi gốc: (a) File Hunter.fbx mới có phải bản chính thức không? Artist xuất lại chỉ Hunter + clip được không? (b) Ánh xạ clip: `Jump_Scary` → Capture? `hit2` → Stunned? `Crouch Walk` dùng khi nào? (c) Bao giờ có clip Walk/Run/Crouch cho TAY? Có chuyển TAY sang model có xương khi mới có Idle không? (d) `Button Pushing` là Interact hay UseRelay? | TAY: rig Humanoid, `TAY.controller`, 13 FBX; Hunter: `Hunter_Locomotion.fbx` + `Hunter_Actions.fbx` | 4.1.9, 4.3 |
| Q18 | ✅ **Đóng 2026-12-12: có minimap thật.** Radar của Hunter Sensor hiện tại có được coi là "bản đồ nhỏ" không, hay cần minimap? | Minimap góc trên phải (UI Design Full tr. 9): sơ đồ phòng/tường dựng từ level (`MinimapPlan`), chấm mục tiêu, chấm Hunter khi Sensor bật | 4.1.7 |
| Q19 | ✅ **Chốt 2026-12-05: Office là Level 3 của Arc 1.** Level Office (công ty AETHER) tương ứng Level nào của Arc 1 (Trung tâm thương mại, Bệnh viện, Ga tàu, Kho vận, Cơ sở clone)? | "Office · Level 03" | 6.1.1 |
| Q20 | ✅ **Chốt: ≥.** Ngưỡng sao "còn dư 0,3 × tổng thời gian" tính là ≥ hay >? | ≥ | 6.8.7 |
| Q21 | Số liệu GDD chưa ghi, đang dùng placeholder: thời lượng Opening của Exit Gate; tỷ lệ nhịp tim theo khoảng cách/cấp và độ đậm nhiễu màn hình; thời lượng hoạt ảnh tủ/ngăn kéo/hộp. | 1,5 s; 70/30, tối đa 30%; 0,35 s | 4.5.4, 4.5.7, 4.3.9 |
| Q22 | ✅ **Chốt 2026-12-05: 400 xu.** Giá một bậc nâng cấp kỹ năng? | 400 xu, một nút mua cả bậc | 4.1.7 (không ghi giá), mockup tr. 24 |
| Q23 | ✅ **Chốt 2026-12-05: ≥ 3/4 tổng sao của Arc trước.** Điều kiện mở Arc kế tiếp? | ≥ 3/4 tổng sao, làm tròn lên | 6.1.3 ↔ 4.4.5 |
| Q24 | ✅ **Chốt 2026-12-05: ngoài phạm vi.** Có làm trang phục không? | Chỉ bộ mặc định, mục mua bị khóa | Mockup Túi đồ và Cửa hàng, tab Trang phục |
| Q25 | ✅ **Chốt 2026-12-05: ngoài phạm vi.** Có làm dịch vụ trực tuyến (tài khoản, diễn đàn, hòm thư) không? | Nút khóa, ghi "ngoài phạm vi dự án" | Mockup đăng nhập/đăng ký, tab Tài khoản, thanh nav sảnh |
| Q26 | Bao giờ có các clip TAY còn thiếu (mục 6.3)? | Bị bắt dùng tư thế thủ tục; ném, Dash, nấp, nằm chưa có clip | 4.1.9 |

---

## 6. Tiến độ 2026-12-05: tích hợp model/animation, nâng cấp, Arc, UI theo mockup

Nguồn: GDD là chuẩn cho luật và thông số; `UI.pdf` và `[Game PrjE] UI Design Full.pdf` là chuẩn cho bố cục và luồng màn hình (số minh họa trong mockup không ghi đè GDD).

### 6.1. Đã triển khai
- **TAY có xương** (`Art/Characters/TAY/Animations/*.fbx`, Humanoid): `Generated/TAY.controller` 3 lớp (Locomotion/Crouch/Jump/Land/StandUp; "Action Full" khi đứng yên; "Action Upper" có mask khi đang chạy), `TayAnimator` đổi trạng thái theo `PlayerController`, nhịp bước (Cadence) theo tốc độ bàn chân đo từ clip, `RootMotionSink` chặn root motion của clip nhảy. Cử chỉ tương tác qua `Interactable.GestureFor`: nhặt thấp/cao, mở cửa/tủ, bấm Relay/cổng, đặt bẫy; mở khóa cửa lặp khi giữ F.
- **Hunter**: `Hunter_Locomotion.fbx` (Idle/Walk/Run) + `Hunter_Actions.fbx` (rình, cúi tìm, kiểm tra chỗ nấp, phá Decoy, choáng, bắt, gầm, giật EMP); `HunterAvatar` chọn trạng thái theo AI, lớp nửa trên cho gầm/giật. GUID `Hunter.controller` giữ nguyên.
- **Nâng cấp kỹ năng** (GDD 4.1.7): một bậc mỗi kỹ năng, mua bằng xu ở Cửa hàng, đổi mọi thông số của bậc cùng lúc. Giá 400 xu lấy từ mockup tr. 24 (GDD không ghi giá), đã chốt giữ nguyên. Save **v3** thêm `upgrades` và `lore`, có migrate từ v1/v2.
- **Vật phẩm cốt truyện** lưu theo ID và ghi hồ sơ xuống đĩa ngay khi nhặt, giữ cả khi thua hoặc rời lượt. Nếu lần ghi đó lỗi (đĩa đầy, không có quyền ghi), hồ sơ được đánh dấu "chưa lưu" và ghi lại ở lần lưu kế tiếp (thua/hết giờ, về sảnh, chơi lại, thắng, thoát game).
- **Chiến dịch**: `Campaign` có 5 Arc theo GDD (tên, bối cảnh, mục tiêu, thời lượng, danh sách Level 6.1.1). Office là Level 3 của Arc 1 (thay vị trí "Ga tàu"); các Level khác hiện tên, ghi "Chưa có trong bản dựng". Arc kế tiếp mở khi đạt ≥ 3/4 tổng sao của Arc trước (tổng = 3 × số Level dự kiến; Arc 1: 12/15). `levelId` vẫn là `office-01` để giữ save.
- **UI theo mockup**: Sảnh (tr. 13, ảnh nền lấy từ mockup), Arc (tr. 11, đếm vật phẩm cốt truyện theo loại từ DataPickup trong màn), Cửa hàng (tr. 24–26), Túi đồ (tr. 15–17), Cài đặt nhiều tab (tr. 18–23: Âm thanh, Hiển thị, Đồ họa, Điều khiển, Tài khoản, Thoát có hộp xác nhận), Hướng dẫn chơi. Pause giữ bố cục tr. 31 (Hiển thị, Điều khiển).
- **Thông tin kỹ năng** (tr. 37–39, 2026-12-11, `bb7f22d1`): nút ⓘ ở màn chuẩn bị mở hộp gồm danh sách kỹ năng, tranh (khóa thì hiện điều kiện mở), Mô tả/Công dụng (GDD 4.1.7, 6.6.2), chỉ số đang áp dụng và hướng nâng cấp, đọc từ `PlayerTuning`. Esc hoặc nút X quay về màn chuẩn bị. Chế độ chụp ảnh của `PerformanceProbe` chụp hộp này cho Burst Sprint và Dash (`ac617318`).
- **Cài đặt mới**: âm lượng tổng/tắt tiếng (AudioListener), hiệu ứng (AudioFeedback), chất lượng tổng thể/bề mặt (chỉ áp dụng trong build), bóng đổ, khử răng cưa, làm mờ chuyển động (bản sao Volume lúc chạy, không sửa asset). **Cập nhật 2026-12-13:** danh sách lựa chọn theo mockup UI Design Full, xem mục 8.
- Build: `-echoBuildDir <thư mục>` cho `BuildWindows` để xuất ra thư mục mới.

### 6.2. Quyết định khi tài liệu mâu thuẫn hoặc thiếu
| Vấn đề | Chọn | Lý do |
|---|---|---|
| Số Arc: GDD 5, mockup Arc 4 | 5 Arc | GDD là chuẩn nội dung. |
| Nâng cấp: mockup có nút riêng từng dòng thông số; GDD một "cơ chế nâng cấp" mỗi kỹ năng | Một nút mua cả bậc | Theo GDD 4.1.7. |
| Số trong mockup thông tin kỹ năng (tr. 37–39: Dash 6→8 m, 8→6 s…) | Dùng số GDD | Số mockup là minh họa. |
| Trang phục | Chỉ bộ mặc định, không bán | Chốt: không ảnh hưởng gameplay, ngoài phạm vi. |
| Nhạc nền, lời thoại | Có thanh trượt, ghi "bổ sung ở khâu hậu kỳ" | Chốt: nhóm làm ở hậu kỳ; phần lớn không có lời thoại. |
| Đăng nhập/đăng ký, Diễn đàn, Hòm thư, đổi mật khẩu, đăng xuất | Hiện "ngoài phạm vi dự án", nút khóa | Chốt: không làm phần máy chủ; game ngoại tuyến. |
| Ngưỡng mở Arc (GDD 6.1.3 "hoàn thành mọi Level" và 4.4.5 "tích lũy sao") | ≥ 3/4 tổng sao của Arc trước, làm tròn lên | Chốt 2026-12-05. |
| Office thay "Ga tàu" ở vị trí Level 3 | Tên 4 Level còn lại giữ theo GDD | Chốt Office = Level 3; GDD chưa có Level văn phòng. |
| "Kéo để xoay" ở sảnh | Không làm | Ảnh nền mockup có TAY vẽ sẵn; chưa có xem trước 3D. |
| Tên tiếng Việt của Decoy (GDD và mockup không ghi) | "Mồi nhử" | Chốt 2026-12-11. |
| Tiêu đề góc trên trái sảnh: mockup ghi "HUNTER" | Giữ "PROJECT ECHO" | Chốt 2026-12-11. |
| Ngưỡng sao: GDD 6.8.7 ghi 30 %/50 % thời gian, mockup UI.pdf tr. 34 ghi 20 %/40 % | 30 %/50 % (GDD) | Chốt 2026-12-12. |
| Thời lượng màn: GDD 2.8.3 ghi 30 phút, GDD 6.8.7 ghi 12–15 phút | 720 s | Chốt 2026-12-12 (`Q01`). |
| Cỡ chữ: bảng type scale ở UI Design Full tr. 22 ghi 24/20 px, các trang mockup vẽ 32/40 px | Theo trang mockup | Chốt 2026-12-12. |

### 6.3. Còn thiếu / bị chặn
- Clip TAY chưa có (GDD 4.1.9): đi lùi/đi ngang khi đứng, nằm/chuyển nằm, nấp (vào/ra tủ), ném, Dash, bắt đầu chạy, dùng Scanner/Sensor, bị bắt, hồi sinh, RightTurn. Bị bắt đang dùng tư thế cúi + nghiêng thủ tục; ném vật phẩm không có hoạt ảnh.
- Cập nhật 2026-12-11 (`47f696eb`): khi cúi, CrouchBack/CrouchLeft/CrouchRight đã nối vào blend 2D theo `MoveX`/`MoveZ`. Khi đứng, TAY quay theo hướng đi nên không cần clip đi lùi/ngang đứng.
- Clip TurnLeft đã import nhưng chưa dùng: TAY chỉ xoay khi đang di chuyển (780°/s, quay 180° trong ~0,23 s) và vừa xoay vừa bước, nên không có lúc nào quay tại chỗ để phát clip 0,5 s. Chốt 2026-12-11: giữ TurnLeft chưa dùng, không thêm hành vi tự quay theo camera (sẽ đổi cảm giác điều khiển và hướng TAY lúc ẩn nấp). Chỉ bổ sung khi chơi thử cho thấy cần; nếu làm RightTurn bằng cách lật gương TurnLeft thì phải kiểm tra lại clip sau khi lật.
- Q08 vẫn mở: `lightSightMultiplier 1.5` là giá trị thử nghiệm, nhóm chốt sau khi chơi thử.

**Chờ nhóm cung cấp (danh sách bàn giao, 2026-12-11)**
- Clip TAY: ném (Throw), bị bắt (Captured), Dash, vào/ra chỗ nấp (HideEnter/HideExit), cùng các clip còn thiếu ở dòng đầu mục này.
- Nội dung 6 manh mối Office (`Office_Level01_Layout.asset`): đang là tiêu đề đánh số và mô tả chung; hai Research File trùng mô tả.
- Âm thanh: âm nền đô thị và các âm khác đang dùng clip tổng hợp thay thế (`AudioFeedback`, vd. `CityPlaceholder`); cần clip thật và nghe thử trên máy demo.
- Ảnh màn khởi động (logo studio, logo game, key art) và tranh Bom khói/Giáp ở Túi đồ đang lấy từ mockup `UI.pdf` (tr. 1, 9, 10, 16): key art gốc trong PDF chỉ 1024×576 nên hơi mờ ở 1080p; cần bản gốc độ phân giải cao nếu muốn nét hơn. Mồi nhử chưa có tranh trong mockup nên vẫn dùng biểu tượng vẽ.
- Chân xuyên sàn ở Land, PickLow, PickHigh, StandUp và blend Crouch: đã sửa 2026-12-12 (mục 7). Còn PlaceMine 3,5 cm và nhịp nhấc 5–9 cm có sẵn trong clip đi khi cúi.
- Chỉ có 1 Level (Office) nên Arc 2 chưa thể mở bằng sao (tối đa 3/15, cần 12); Arc 2–5 cũng chưa có nội dung.
- Burst Sprint: từ `8f83a921`, Office (Level 3 Arc 1) coi như người chơi đã có Burst Sprint (`Campaign.EarnedBefore`, GDD 6.6.2 "sau Level đầu tiên của Arc 1"), nên hoàn thành Office không mở thêm kỹ năng (`completionUnlock: None`). Khi có Level 1 thì đặt `completionUnlock = BurstSprint` cho Level đó.
- Đã chốt 2026-12-05: Q22 giữ 400 xu; Q23 3/4 tổng sao; Q24 trang phục và Q25 dịch vụ trực tuyến ngoài phạm vi; nhạc nền/lời thoại làm ở hậu kỳ. Còn Q26: bổ sung clip TAY ở trên.

---

## 7. Review bàn giao 2026-12-12

Đối chiếu GDD, `IMPLEMENTATION_PLAN.md`, hai PDF mockup và FBX trong `Docs/Design` với project; sửa theo quyết định của nhóm. Q02–Q04, Q08–Q11, Q14–Q16, Q21, Q26 giữ nguyên thông số.

### 7.1. Kết quả audit
- 16 FBX trong `Art` trùng từng byte với `Docs/Design` (Map office, mainChar-finalModel, 13 FBX hoạt ảnh TAY, 2 FBX Hunter). Không có GUID hay script bị mất.
- Comment cũ dẫn "Gameplay Specification", "GDD Draft", "D09"… đã đổi sang mục GDD hoặc mã Qxx.
- Tên Arc 5 sửa thành "Cơ sở nguồn" (Origin Facility); Level 4 của Arc 5: "Lõi hệ thống và khu vực đối diện Original Subject A" (GDD 6.1.1).

### 7.2. Đã sửa
- **Office có 3 container** (GDD 4.4.3, 4.5.4): gói 02 trong Ngăn kéo (13; −6,3, quay 90°), gói 04 trong Hộp lưu trữ (−1,65; −44, quay 270°), gói 05 trong Tủ đồ (7,45; −41,1, quay 180°); 3 gói còn lại để ngoài. Ghi trong `Office_Level01_Layout.asset` và `LevelLayouts.FillOffice`. Kiểm tra: không chồng collider hay mesh nội thất, điểm đứng trước tủ nằm trên NavMesh, với tới được bằng F, có đường đi từ điểm xuất phát của TAY và của Hunter. Test `OfficeContainersHoldDataClearOfFurnitureAndReachable`.
- **Chân xuyên sàn**: Land và PickLow đổi sang "Based Upon Feet" (`heightFromFeet`, cờ `feet` trong `CharacterModels.TayClips`, nên `ConfigureTayImport` không ghi đè). Đo trên prefab TAY: Land 1,7 → 0,1 cm, PickLow 8,4 → 1,6 cm. Clip khác giữ cấu hình root cũ. Test `TayLandAndPickLowKeepFeetOnTheFloor`. Bổ sung theo mục 7.4: StandUp, PickHigh và blend Crouch.
- **Dọn project**: xóa `Art/Characters/Hunter/Hunter.fbx` (bản cũ, không còn dùng), phần thừa của template URP (`Assets/Scenes/SampleScene.unity`, `Assets/TutorialInfo`, `Assets/Readme.asset`) và package collab-proxy, multiplayer.center, visualscripting. **Giữ** Volume Profile của `PC_RPAsset` và `Mobile_RPAsset` (Bloom, Vignette, Tonemapping, Motion Blur; xóa sẽ đổi hình ảnh mọi scene), đổi tên `SampleSceneProfile.asset` → `ECHO_VolumeProfile.asset` (mục 7.4). Giữ scene/layout Sandbox và `TayAvatar.cs`.
- **Báo cáo Editor** (Analyze Office Map, Previews, Audit Rendering, Office mesh review, doorway diagnostics) ghi vào `Library/ProjectECHO/Reports` (`OfficeLevelTools.ReportFolder`), không còn tạo file trong `Docs/Technical`.
- Import `Map office (Tong hop).fbx`: tắt camera và animation (file không có hai thứ này); giữ đèn vì `OfficeLighting` dùng đèn trong FBX.
- Bỏ cảnh báo CS0618 ở `OfficeLook` (Unity 6 không còn tự bake), bỏ 3 log thừa lúc chạy. Serialize lại `TAY_Tuning`, `Hunter_Office_Profile`, `Office_Level01_Rules`: trường mới mang đúng giá trị mặc định, không đổi số.

### 7.3. Kiểm tra (Unity 6000.3.29f1 batch trên `D:\EchoVerify`)
- `dotnet build`: Echo.Runtime, Echo.Editor, Echo.EditMode.Tests, Echo.PlayMode.Tests đều 0 lỗi, 0 cảnh báo. Log Unity: 0 lỗi/cảnh báo CS; còn 1 shader warning trong package URP (`DebugOccluder.shader`) và thông báo URP tự bổ sung override cho Default Volume Profile khi build (ngoài code dự án).
- Test: EditMode 108/108, PlayMode 99/99 pass; 0 NullReference/MissingReference.
- Audit render Office: chỉ dùng shader URP Lit/Unlit, không có material lỗi.
- UI: chụp 39 màn (sảnh, Arc, chuẩn bị, thông tin kỹ năng, túi đồ, cửa hàng, cài đặt các tab, HUD cấp 1–4, bị bắt, Relay, cổng mở, Complete 1★/3★, Game Over, Pause các tab) ở 1280×720 cửa sổ, 1920×1080 toàn màn hình, 1600×1000 cửa sổ (16:10, đại diện 1920×1200) và 1896×800 cửa sổ (≈21:9, đại diện 2560×1080; màn hình máy kiểm tra tối đa 1920×1080). CanvasScaler 1920×1080, match 0,5 nên bố cục chỉ phụ thuộc tỉ lệ khung. Không có chữ tràn, chồng HUD hay lệch neo; ở 16:10 dòng trạng thái dưới đáy xuống 2 dòng, vẫn nằm giữa hai cụm hai bên.
- `BuildWindows -echoBuildDir`: thành công (282 MB).

### 7.4. Hoàn thiện sau duyệt (2026-12-12)
- **Chân chạm sàn** (đo bằng mesh bake trên prefab TAY, độ lún so với lúc đứng):

  | Clip | Trước | Sau | Cách sửa |
  |---|---|---|---|
  | StandUp | 9,5 cm | 3,1 cm | "Based Upon Feet" |
  | PickHigh | 8,0 cm | 1,1 cm | "Based Upon Feet" |
  | Crouch (đứng yên / tiến / lùi / trái / phải) | 8,3 / 7,3 / 7,2 / 9,0 / 7,7 cm | 0,3 / 0 / 0 / 1,0 / 0 cm | Độ bù chung `CrouchLift` = −0,1125 (≈ nâng 8 cm) cho cả 5 clip |

  Blend Crouch không dùng "Based Upon Feet": Unity tính độ bù riêng từng clip (CrouchBack chỉ được nâng 0,7 cm, các hướng khác 6–7 cm), khiến TAY tụt khoảng 6 cm khi đổi sang đi lùi. Các clip đi khi cúi có sẵn một nhịp nhấc chân 5–9 cm trong khoảng 20 % mỗi bước (trước đây các pha còn lại lún 5–8 cm). Mọi clip khác cho số đo giống hệt trước khi sửa. Test `TayGroundedClipsKeepFeetOnTheFloor` kiểm cả 9 trường hợp.
- **Volume Profile**: `Assets/Settings/SampleSceneProfile.asset` đổi tên thành `ECHO_VolumeProfile.asset` bằng `AssetDatabase.RenameAsset`, GUID giữ nguyên, `PC_RPAsset` và `Mobile_RPAsset` vẫn trỏ đúng. Không dùng tên `DefaultVolumeProfile.asset` vì tên này đã là Default Volume Profile toàn cục của URP (`UniversalRenderPipelineGlobalSettings`).
- Kiểm tra lại: `dotnet build` 4 assembly 0 lỗi, 0 cảnh báo; EditMode 108/108, PlayMode 99/99; `BuildWindows` thành công.

---

## 8. Đối chiếu lại GDD và mockup 2026-12-13

### 8.1. Đã sửa
- **Cài đặt theo mockup UI Design Full:**
  - Chế độ màn hình (tr. 32): Toàn màn hình (`ExclusiveFullScreen`), Cửa sổ viền (`Windowed`), Cửa sổ không viền (`FullScreenWindow`, giữ làm mặc định khi khôi phục).
  - Khử răng cưa (tr. 62): NONE, FXAA, SMAA, TAA (thêm TAA).
  - Chất lượng tổng thể, bề mặt, bóng đổ (tr. 53): Cao, Trung bình, Thấp.
    - Tổng thể: Cao = mức `PC`; Trung bình = mức `PC`, render scale 0,9; Thấp = mức `Mobile`.
    - Bề mặt: giảm 0 / 1 / 2 mip.
    - Bóng đổ: Cao = như thiết kế ánh sáng; Trung bình = bóng mềm đổi thành bóng cứng; Thấp = chỉ đèn hướng đổ bóng cứng. Bỏ mức Tắt vì mockup không có.
  - Tùy chọn đã lưu của bản cũ được đổi sang khóa mới: chất lượng `Mobile` thành Thấp, `PC` thành Cao; bóng đổ Thấp hoặc Tắt thành Thấp.
- README: Hunter lên cấp thì nhanh hơn và góc nhìn rộng hơn; tầm nhìn luôn 8 m; nghe 15 m từ cấp 3 (GDD 4.3.5).
- File này: đánh dấu mục 3.1–3.2 là ảnh chụp 2026-12-03, sửa hiện trạng Q17, danh sách Phase 0, thêm Q22–Q26 vào bảng mục 5.
- **Chỗ nấp Nằm ở Office** (GDD 2.2.2, 4.5.5; nhóm giao tự chọn vị trí):
  - Vị trí: khe 0,89 m giữa tường (z −29,64) và lưng sofa sảnh `Lobby sofa A | base.001` (cao 1,19 m). TAY nằm dọc sofa tại (−9,4; −30,085), vào/ra ở đầu đông sofa (−7,8; −31,4), cạnh tủ hồ sơ.
  - Hunter không vào được khe (NavMesh không phủ). Không điểm NavMesh nào trong 12 m (tầm nhìn 8 m × hệ số đèn pin) thấy được mắt TAY lúc nằm. Hunter vẫn tới lối vào kiểm tra được khi TAY nấp quá lâu (Q10).
  - `HidePoint.insideFacing`: hướng TAY khi đã vào chỗ nấp, để nằm dọc vật che. Để 0 thì giữ cách cũ (quay về phía lối ra).
  - Tư thế: chưa có clip Prone (Q26) nên `TayAnimator` đặt dáng đứng yên nằm sấp bằng cách xoay node Visual 90° (`proneTilt`, `proneCenter`, `proneLift`), giống cách làm tạm cho bị bắt và lướt. Đang vào hoặc ra thì dùng dáng cúi. Có clip Prone thì thay.
  - Test: `OfficeProneHideSpotKeepsTayOutOfSightBehindTheLobbySofa`, `TayLiesFlatInAProneHideSpotAndGetsUpToLeave`. Unity 6000.3.29f1 batch trên `D:\EchoVerify`: EditMode 109/109, PlayMode 100/100; `dotnet build` 4 assembly 0 lỗi, 0 cảnh báo.

- **Hiệu ứng nhặt gói dữ liệu tạm** (GDD 4.4.3 "âm thanh, hiệu ứng thu thập và cập nhật HUD"; GDD 4.8 VFX còn trống):
  - `DataPickupEffect` dùng lại hologram có sẵn của gói (vòng holo, cột sáng; material Unlit cộng màu đã có trong build). Vòng nở gấp 5 và bay lên 0,35 m, cột sáng vọt cao và thu mảnh, chớp đèn cyan (cường độ 1,5, tầm 2,5 m). Tất cả mờ dần rồi tự hủy sau 0,7 s.
  - Không collider, không đổ bóng, đứng yên khi Pause. Chỉ phát khi nhặt thành công (không phát lúc Pause hay lúc gói xuất hiện lại).
  - Thay bằng VFX thật khi GDD 4.8 có thiết kế.
  - Test `CollectingDataPlaysAFadingEffectFromItsHologram`. PlayMode 101/101, EditMode 109/109; `dotnet build` 4 assembly 0 lỗi, 0 cảnh báo.

### 8.2. Còn lệch, chờ nhóm
- Cập nhật 14/12/2026. Office đã dùng năm mẫu 3D riêng cho sáu gói dữ liệu theo GDD 4.4.2. Xem [đợt kiểm tra bản RC](OFFICE_RC_REVIEW.md) để biết phạm vi xác minh và các mục cần duyệt.
