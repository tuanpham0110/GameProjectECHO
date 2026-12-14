# PROJECT ECHO

Bản Windows 1.0.0 gồm một màn Office chơi ngoại tuyến. Các Arc còn lại chỉ hiển thị trong giao diện chọn màn.

## Chạy dự án

1. Dùng Unity Hub để cài Unity Editor `6000.3.29f1`.
2. Với gói ZIP source bàn giao, giải nén toàn bộ vào một thư mục mới. Gói này đã chứa các tài nguyên thật. Nếu lấy source từ GitHub, cài Git LFS, clone repo rồi chạy `git lfs pull` tại thư mục dự án.
3. Trong Unity Hub, mở thư mục chứa `Assets`, `Packages` và `ProjectSettings`. Đợi Unity cài package và import tài nguyên. Các FBX dùng cho game nằm trong `Assets/_ProjectECHO/Art`.
4. Mở `Assets/_ProjectECHO/Scenes/Office_Level01.unity` rồi nhấn **Play**.

## Kiểm thử

Trong Unity, mở **Window > General > Test Runner** và chạy hai nhóm **EditMode** và **PlayMode**.

## Đóng gói Windows x64

1. Trong Unity Hub, cài hỗ trợ build Windows cho bản Editor trên. Mở scene Office và lưu các thay đổi.
2. Chọn **Tools > Project ECHO > Build Windows x64**. Unity kiểm tra scene và đường đi trước khi tạo bản chơi trong `Builds/Windows/`.
3. Giữ `ProjectECHO.exe` cùng các thư mục dữ liệu và thư viện đi kèm. Loại thư mục có tên kết thúc bằng `DoNotShip` khỏi gói phát hành và kèm hai giấy phép font bên dưới.

Hồ sơ Windows nằm trong `%USERPROFILE%\AppData\LocalLow\NCL TAY Studio\ProjectECHO`. Khi chưa có hồ sơ ở đó, game đọc tiến độ cũ từ `DefaultCompany\ProjectECHO`. Cài đặt âm thanh, đồ họa và điều khiển dùng giá trị mặc định khi chuyển sang tên studio mới.

## Giấy phép

Font Inter và SUSE dùng giấy phép SIL Open Font License. Xem các tệp `*-OFL.txt` trong `Assets/_ProjectECHO/Resources/Fonts/`.
