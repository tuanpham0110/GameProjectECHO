# PROJECT ECHO

![PROJECT ECHO](Assets/_ProjectECHO/Resources/UI/Art/boot_keyart.jpg)

Game kinh dị lén lút góc nhìn thứ ba, làm bằng Unity 6 (URP). Người chơi điều khiển TAY, đột nhập văn phòng công ty AETHER để lấy dữ liệu, truyền ra ngoài và thoát thân trong khi một Hunter săn đuổi.

*A third-person stealth horror game built with Unity 6 (URP).*

## Lối chơi

- **Mục tiêu:** tìm 6 gói dữ liệu, kích hoạt Data Relay rồi đứng trong vùng truyền 20 giây, sau đó ra cổng thoát trước khi hết 12:00.
- **Hunter** lên cấp theo số dữ liệu đã lấy: PATROL → SEARCH → HUNT → LOCKDOWN. Mỗi cấp nhanh hơn và có góc nhìn rộng hơn (90° → 150°); tầm nhìn cơ bản là 8 m, tăng lên 12 m khi TAY bật đèn pin. Từ cấp HUNT, Hunter nghe được tiếng động trong 15 m. Bị bắt mất tối đa 2 gói, giáp bảo vệ dữ liệu. Đồng hồ vẫn chạy.
- **Ẩn nấp:** cúi, nằm trong chỗ nấp, núp trong tủ. Đèn pin giúp soi vật phẩm nhưng làm Hunter thấy TAY từ xa hơn.
- **Đồ đạc:** một số gói dữ liệu nằm trong ngăn kéo, hộp lưu trữ hoặc tủ đồ; phải mở ra mới nhặt được.
- **Kỹ năng** (chọn 1 trong số đã mở trước mỗi màn). Hồ sơ mới ở Office có Bứt tốc. Tốc biến và Cảm biến mở từ Arc 2 và Arc 3, chưa thể mở qua tiến trình của bản một màn.

  | Kỹ năng | Tác dụng |
  |---|---|
  | Tốc biến (Dash) | Lướt ngắn về phía trước, vượt vật thấp |
  | Bứt tốc (Burst Sprint) | Tăng tốc trong thời gian ngắn |
  | Cảm biến (Hunter Sensor) | Hiện vị trí Hunter trên minimap |

- **Vật phẩm:** Bẫy EMP, Bom choáng, Bom khói, Giáp, Mồi nhử, Đèn pin.
- **Đánh giá:**
  - 1★ khi hoàn thành.
  - 2★ khi còn ≥ 30 % thời gian và bị bắt tối đa 2 lần.
  - 3★ khi còn ≥ 50 % thời gian và không bị bắt.
- **Tiến trình:**
  - Xu nhận được = 100 + số giây còn lại làm tròn xuống, dùng xu nâng cấp kỹ năng ở Cửa hàng (400 xu một bậc).
  - Chiến dịch gồm 5 Arc; Arc kế tiếp mở khi đạt ≥ 3/4 tổng sao của Arc trước.

### Điều khiển

| Phím | Hành động |
|---|---|
| WASD, chuột | Di chuyển, xoay camera |
| Shift | Chạy |
| Ctrl | Cúi |
| Space | Nhảy |
| F | Tương tác, mở tủ, nhặt đồ |
| C | Nằm / ngồi nấp |
| E | Dùng kỹ năng |
| T | Bật / tắt đèn pin |
| 1–4, Q | Chọn và dùng vật phẩm |
| Esc | Tạm dừng |

Menu dùng phím mũi tên, Enter và Esc.

## Trạng thái hiện tại

- Chơi được trọn một màn: **Văn phòng AETHER (Arc 1 · Level 3)**, có sảnh, màn Arc, chuẩn bị, túi đồ, cửa hàng, cài đặt, HUD và màn kết quả theo mockup UI.
- Các Level và Arc khác đã có tên và vị trí trong chiến dịch nhưng chưa có nội dung.
- Còn chờ nhóm Art/Design/Audio:
  - một số clip hoạt ảnh TAY;
  - âm thanh thật (hiện là âm tổng hợp tạm);
  - lore chính thức cho 6 gói dữ liệu;
  - tranh Arc 5.

  Chi tiết ở mục 6.3 của [IMPLEMENTATION_PLAN.md](Docs/Technical/IMPLEMENTATION_PLAN.md).

Xem [hướng dẫn chơi Office](Docs/Technical/OFFICE_QUICK_START.md), [kết quả kiểm tra bản RC](Docs/Technical/OFFICE_RC_REVIEW.md) và [báo cáo rà soát Office ngày 14/12/2026](Docs/Technical/HANDOVER_REVIEW_2026-12-14.md) về kết quả kiểm thử, những điểm khác mockup và các mục còn chờ duyệt.

## Yêu cầu

- Unity **6000.3.29f1**.
- Windows x64. Bản dựng hiện chỉ cấu hình cho Windows.
- Các package chính:
  - Universal RP 17.3
  - Input System
  - Cinemachine 3
  - AI Navigation
  - Unity Test Framework

  Unity tự cài khi mở project.

## Bắt đầu

1. Clone repo và mở thư mục bằng Unity Hub (Unity 6000.3.29f1).
2. Mở scene `Assets/_ProjectECHO/Scenes/Office_Level01.unity` rồi bấm Play.

### Build bản Windows

- **Trong Editor:** `Tools > Project ECHO > Build Windows x64`, kết quả ở `Builds/Windows`.
- **Dòng lệnh:**

  ```
  Unity.exe -batchmode -quit -projectPath <thư mục project> -executeMethod ProjectEcho.Editor.OfficeLevelTools.BuildWindows -echoBuildDir <thư mục xuất>
  ```

  Đóng Unity Editor đang mở project đó trước khi chạy, hoặc chạy trên một bản sao của project.

### Chạy test

Mở `Window > General > Test Runner` rồi chạy hai tab:
- **EditMode:** dữ liệu, lưu hồ sơ, layout, import model.
- **PlayMode:** gameplay, AI, menu, hoạt ảnh.

Dòng lệnh:

```
Unity.exe -batchmode -projectPath <thư mục project> -runTests -testPlatform EditMode -testResults results.xml
```

## Cấu trúc thư mục

```
Assets/_ProjectECHO/
  Art/         Model, hoạt ảnh (TAY, Hunter) và map văn phòng
  Editor/      Công cụ dựng level, import nhân vật, build (menu Tools > Project ECHO)
  Generated/   Animator controller, NavMesh, asset sinh từ công cụ Editor
  Prefabs/     TAY, Hunter, đạo cụ
  Resources/   Font và ảnh UI
  Runtime/     Code gameplay, AI Hunter, HUD và menu
  Scenes/      Office_Level01 (màn chính), Sandbox/Blockout_Sandbox (thử nghiệm)
  Settings/    Thông số TAY, Hunter, level, layout và URP
  Tests/       EditMode và PlayMode
Docs/
  Design/      File nguồn FBX/Blend của nhân vật, hoạt ảnh và map
  Technical/   IMPLEMENTATION_PLAN.md: đối chiếu GDD, tiến độ, quyết định, câu hỏi còn mở
```

GDD và mockup UI (PDF) được lưu cục bộ trong `Docs/Design`, không theo dõi bằng Git.

### Công cụ Editor hay dùng (`Tools > Project ECHO`)

| Menu | Việc |
|---|---|
| Setup Gameplay | Dựng lại TAY, Hunter, vật phẩm, cửa, Relay, cổng theo layout |
| Bake Navigation | Bake NavMesh cho màn |
| Apply Character Models | Cấu hình import và Animator cho TAY, Hunter |
| Run Validation | Kiểm tra scene có đủ thành phần gameplay |
| Analyze Office Map, Audit Rendering | Báo cáo bản đồ và render, ghi vào `Library/ProjectECHO/Reports` |
| Build Windows x64 | Build bản Windows |

## Giấy phép tài nguyên

Font Inter và SUSE dùng giấy phép SIL Open Font License; xem `Assets/_ProjectECHO/Resources/Fonts/*-OFL.txt`.
