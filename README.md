# PROJECT ECHO

Bản Windows 1.0.0 gồm một màn Office chơi ngoại tuyến. Các Arc còn lại chỉ hiển thị trong giao diện chọn màn.

## Chạy dự án

Cài Git và Git LFS. Dùng Unity Hub để cài Unity Editor `6000.3.29f1`. Trước khi mở dự án lần đầu, lấy mã nguồn và tài nguyên bằng các lệnh sau.

```sh
git lfs install
git clone https://github.com/tuanpham0110/GameProjectECHO.git
cd GameProjectECHO
git lfs pull
```

Trong Unity Hub, mở thư mục `GameProjectECHO` chứa `Assets`, `Packages` và `ProjectSettings`. Đợi Unity cài package và import tài nguyên, sau đó mở `Assets/_ProjectECHO/Scenes/Office_Level01.unity` rồi nhấn **Play**.

Các FBX dùng cho game nằm trong `Assets/_ProjectECHO/Art`. Khi cập nhật dự án, chạy `git pull` và `git lfs pull` trước khi mở Unity.

## Kiểm thử

Trong Unity, mở **Window > General > Test Runner** và chạy hai nhóm **EditMode** và **PlayMode**.

Sau khi đổi bản đồ hoặc đèn, chạy **Tools > Project ECHO > Bake Office Lighting** trước khi build. Để dựng lại toàn bộ Office từ dữ liệu thiết kế rồi bake trong cùng một phiên Unity, dùng `-executeMethod ProjectEcho.Editor.OfficeLook.RebuildAndBake`. Lệnh này tạo lại scene và sẽ thay thế chỉnh sửa thủ công trong scene.

Để kiểm tra hoạt ảnh ngoài Editor, chạy trong thư mục bản Windows bằng PowerShell.

```powershell
.\ProjectECHO.exe -echoVerify -logFile verify.log
```

Chế độ này cần GPU, dùng hồ sơ tạm và tự thoát. Tìm `[verify] PASS` trong log. Bài kiểm tra xác nhận chỉ máy tím trong phòng server nhận dữ liệu, máy biểu đồ ở sảnh không có tương tác, TAY đặt được EMP giữa ô cửa phòng server và tại lối vào, Hunter phát đúng clip đi nhanh, bốn hiệu ứng chuyển động, khói chặn tầm nhìn đến khi tan và cảnh bắt chuyển về trạng thái chơi sau khi hồi sinh. Mở các ảnh `verify-*.png` trong thư mục làm việc để xem phòng server, Relay, máy ở sảnh (`verify-console.png`), EMP ở cửa (`verify-door-emp.png`), dáng đi của Hunter, bẫy trước khi kích hoạt, từng hiệu ứng, khói sắp tan và góc máy thấp trong cảnh bắt.

### Đo hiệu năng Office

Chạy file Windows có cửa sổ để ánh sáng gián tiếp hiển thị đúng. Khi so sánh, giữ nguyên GPU, độ phân giải, chất lượng và đóng các phiên Unity đang chạy. Mỗi lần đo nên dùng thư mục riêng để tránh ghi đè ảnh.

```powershell
.\ProjectECHO.exe -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -echoPerf -echoPerfOut Logs/Office/perf.md -logFile perf.log
```

Thêm `-echoPerfVariant fixed` để chỉ đo 12 góc cố định. Biến thể `fixed,noceiling` tắt riêng các đèn Spot mang tên bắt đầu bằng “Trần ” và ghi số đèn đã tắt vào báo cáo. Scene đã tối ưu chỉ còn đèn trần bake nên số này phải bằng 0.

## Đóng gói Windows x64

1. Trong Unity Hub, cài hỗ trợ build Windows cho bản Editor trên. Mở scene Office và lưu các thay đổi.
2. Chọn **Tools > Project ECHO > Build Windows x64**. Unity kiểm tra scene và đường đi trước khi tạo bản chơi trong `Builds/Windows/`.
3. Giữ `ProjectECHO.exe` cùng các thư mục dữ liệu và thư viện đi kèm. Loại thư mục có tên kết thúc bằng `DoNotShip` khỏi gói phát hành và kèm hai giấy phép font bên dưới.

Hồ sơ Windows nằm trong `%USERPROFILE%\AppData\LocalLow\NCL TAY Studio\ProjectECHO`. Khi chưa có hồ sơ ở đó, game đọc tiến độ cũ từ `DefaultCompany\ProjectECHO`. Cài đặt âm thanh, đồ họa và điều khiển dùng giá trị mặc định khi chuyển sang tên studio mới.

## Giấy phép

Font Inter và SUSE dùng giấy phép SIL Open Font License. Xem các tệp `*-OFL.txt` trong `Assets/_ProjectECHO/Resources/Fonts/`.
