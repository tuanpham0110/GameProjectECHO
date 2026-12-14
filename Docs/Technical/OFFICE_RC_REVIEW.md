# Project ECHO · Nghiệm thu kỹ thuật Office RC

Đợt kiểm tra 14–15/12/2026.

**Phạm vi kiểm tra** gồm bản Windows x64 của Văn phòng AETHER, Arc 1 màn 03. Chỉ có một màn chơi được. [Hướng dẫn chơi](OFFICE_QUICK_START.md) đi kèm ZIP. Báo cáo này cập nhật [lần kiểm tra trước](HANDOVER_REVIEW_2026-12-14.md).

## Đối chiếu các thay đổi

| Căn cứ | Thay đổi trong bản RC | Giới hạn |
| --- | --- | --- |
| Rig Idle, Walk | `TaySkinRepair` chỉ áp dụng cho SHA-256 của FBX Idle đã xác minh. Đọc [bảng trọng số](../../Assets/_ProjectECHO/Editor/TAY_Cube012_Walk_weights.csv) theo tên xương và tọa độ, đổi cm sang m và đảo X. Đủ 446 điểm, tương ứng 927 đỉnh Unity sau khi tách UV. Đối chiếu với dữ liệu thô cho sai số trọng số tối đa dưới 0,000001. Cả 14.375 đỉnh còn lại của Cube.012 giữ nguyên. | Unity vẫn báo 446 điểm thiếu xương trước bước xử lý sau import. FBX gốc cần Art sửa nếu dùng ngoài Unity. Khi thay nguồn, phần bù tự ngừng. Cần xác minh lại rig mới trước khi phát hành. |
| GDD 4.1.9, trang 29–30 | Idle 3 giây, CrouchIdle 2 giây, StandUp 0,6 giây theo thông số đề xuất. Giữ nhịp bước theo đo đạc, chiều cao các động tác và vòng rình Hunter của lần sửa trước. Dùng lại động tác PushButton dài 1,5 giây khi TAY đứng yên, đúng hướng trước máy Relay và đang truyền. | Phạm vi cử chỉ đặt ở 1,5 m, vùng truyền vẫn 3 m. Rời bảng không ngắt luật truyền trong vùng. Chưa có clip UseRelay riêng, tư thế rình đứng yên của Hunter gần như tĩnh. |
| GDD 4.4.2–4.4.3, trang 48–49 | Sáu điểm nhặt có năm hình dạng. Hồ sơ điện tử, lõi ký ức, thẻ định danh, ống DNA và thẻ khóa dùng chung vòng và cột sáng. Giữ nguyên ID lưu, vị trí, phạm vi, vật chứa và logic nhặt. Khóa truy cập lấy hình từ GDD trang 48 cho mục vật phẩm cốt truyện trên màn Arc và phần thưởng khi thắng. | Mẫu 3D được dựng theo hình minh họa và chất liệu Office. Chờ duyệt thẩm mỹ. Cốt truyện dùng mô tả theo loại như Q13. |
| FBX Office và layout | Tắt Cube.006 và Wall.046 ngoài sàn trong model import và prefab va chạm. Khi dựng lại bỏ qua hai đối tượng này nếu chúng vẫn nằm ngoài sàn. Không di chuyển cửa, tường, sàn hoặc mốc nhiệm vụ. | Không dịch cụm lá và cánh làm mát theo hộp bao. Một phần hình học thực dưới sàn 13,5–21,6 cm. Art cần kiểm tra cùng chậu và vỏ máy. Chưa bake lại ánh sáng gián tiếp hay phản xạ. |
| GDD 4.5.6–4.5.7 và UI | Tạm dừng giữ nguyên độ sáng màn Relay. Sau truyền chỉ dẫn đi tới cổng, không báo cổng đã mở khi còn chuyển động. Lượt mới xóa dữ liệu lần bắt trước. Hướng dẫn nêu tầm nhìn thường 8 m, khi bật đèn pin 12 m. | Thời gian mở cổng và hệ số đèn pin là thông số đang dùng trong Office. |
| UI Design Full trang 27, 48 và UI trang 34–35 | Bổ sung ảnh thắng, hết giờ, truyền dữ liệu, điều khiển và thẻ khóa vào quy trình kiểm tra. | GDD 6.8.7 và Q20 ưu tiên hơn số minh họa. Office có 6 gói. Ngưỡng sao 30% và 50% kèm số lần bắt. Thưởng 100 cộng số giây còn lại làm tròn xuống. |

## Phát hiện ở vòng kiểm tra cuối

- Màn kết quả từng hiển thị 11:37 nhưng thưởng 696 giây. Khi chốt lượt, hiển thị 11:36 tương ứng 696 giây. Trong khi chơi đồng hồ vẫn đếm ngược và làm tròn lên để không hiện 00:00 trước hạn. Màn thất bại không cộng xu hay sao.
- Dời hướng dẫn nhiệm vụ xuống dưới đường viền vòng đếm. Bỏ nhắc bấm F tại Relay khi đã truyền hoặc đang truyền. Khi mất dữ liệu, tương tác trở lại.
- Arc cuối không báo mở thêm Arc. Thẻ Arc 5 dùng ký hiệu khóa của bộ UI. Bản thử đầu phát hiện nhãn “Lõi hệ thống và khu vực đối diện Original Subject A” cần 42 px trong ô chữ 39 px. Bản cuối dành 50 px cho nhãn dài và tăng khung ngoài, giữ tên đầy đủ. Nút Vào Level vẫn khóa.
- Công cụ Validate Project kiểm tra rig đang dùng và cảnh báo nếu Office mở kỹ năng thử. Bản được kiểm tra có danh sách kỹ năng thử trống.

## Xác minh

- Unity 6000.3.29f1, bản sao tách khỏi thư mục làm việc. So lại SHA-256 của 17 cặp FBX trong Assets và Docs. Tất cả giống nhau. Kiểm tra 328 GUID trong Assets/_ProjectECHO, không trùng, không thiếu meta.
- Đạt 116/116 EditMode và 102/102 PlayMode trên lần chạy cuối, không bỏ qua bài nào. Test Office dùng hồ sơ trống tách biệt, so cả năm mẫu trong cảnh và sáu lần nhặt, kiểm tra cử chỉ, giữ sáng khi tạm dừng, thoát qua cổng, sao, xu, chơi lại, hết giờ và đọc lại hồ sơ. Test này gọi trực tiếp các tương tác và tua thời gian.
- Kiểm tra NavMesh đạt 77/77 tuyến tới các mục tiêu, cửa, waypoint và lối ra. Dữ liệu bake và scene trong repo không thay đổi.
- Windows 1920×1080 cửa sổ, cấu hình PC, Direct3D 11, GTX 1650, tắt vSync. Khi tạm ngăn bắt, đạt 16/16 điểm trong 75 giây, trung bình 109 FPS, p95 12,4 ms, khung dài nhất 54,1 ms. Với luật bắt bật, 60 giây đạt 106 FPS, p95 12,1 ms, khung dài nhất 54,4 ms, qua 2/8 điểm và bị bắt 10 lần. Tuyến này khởi đầu với đủ dữ liệu để đo truy đuổi. Unity chạy kiểm thử song song trong một phần thời gian. Đây là số đo trên một máy, không phải cam kết hiệu năng hay kết luận độ khó.
- Unity giảm một nửa độ phân giải bóng đèn phụ để chứa sáu bản đồ bóng trong atlas 2048. Log có Curl 35 do kết nối bị đặt lại, không xác định được đích. Bản chạy thoát với mã 0. Không thấy lỗi biên dịch hay ngoại lệ làm dừng game. Thiết lập tự sinh khi Unity build trên bản sao không chép vào ProjectSettings của repo.
- QA/UI-Office.html chứa 27 ảnh game, 14 trang PDF tham chiếu và 3 ảnh dựng mẫu. Kiểm tra đủ 44 ảnh nhúng riêng biệt và đối chiếu SHA-256 từng ảnh game với tệp chụp. Các ảnh menu dùng hồ sơ thử sao từ máy. Kết quả thắng và hết giờ dùng tương tác tự động, tua thời gian và tạm ngừng Hunter. Ở ảnh thắng, còn 11:36 tương ứng 696 giây, nhận 796 xu.
- Mở ảnh dựng bằng Unity ở ba tệp QA/Evidence.png, QA/TAY.png, QA/Hunter.png. Vật phẩm được tắt cột sáng và vòng hologram để xem hình dạng riêng. Có năm tư thế TAY và năm mẫu Hunter. Không thấy mảng kéo dài từ tay hay đùi về hông trong các khung này. Ảnh đặt các mẫu cạnh nhau để đối chiếu nên tay Hunter có chỗ chồng lên mẫu bên cạnh. Đây là ảnh tĩnh dưới ánh sáng kiểm tra, không thay thế duyệt chuyển động liên tục trong cảnh.
- Thư mục cục bộ `Builds/Office-RC-20261214` có ZIP và QA tách riêng. Đã so 631 tệp dưới `Assets/_ProjectECHO` với bản sao dùng để kiểm thử. ZIP Windows x64 có 173 tệp gồm hướng dẫn tiếng Việt, không gồm thư mục BurstDebugInformation_DoNotShip. Đã kiểm tra CRC và so nội dung từng tệp với nguồn đóng gói. ZIP dài 100.869.795 byte, SHA-256 `af58ce2282d4295244cbc6e31571595b24b6e3f8f2a580fe58dd52ed5560030a`.

## Điều kiện bàn giao

1. Chốt bằng văn bản phạm vi một màn Office. Các màn còn lại chưa có nội dung. Arc 2 cần 12/15 sao, Office cung cấp tối đa 3. Không thể mở toàn chiến dịch hoặc hai kỹ năng về sau bằng hồ sơ mới. Dịch vụ trực tuyến và mua trang phục nằm ngoài Q24–25.
2. Duyệt động tác thực trên máy mục tiêu, nhất là khi chạy, cúi chéo, nhặt thấp, rình, nấp và chuyển hướng. Còn thiếu clip riêng cho một số thao tác như ném, nằm, lướt và bị bắt. Hiệu ứng nhặt, âm thanh tổng hợp, hình Arc 5 và lore cần nhóm nội dung xác nhận.
3. Chơi bằng bàn phím và chuột từ hồ sơ mới tới khi thắng với Hunter hoạt động. Kiểm tra cửa khóa, ngăn kéo, độ khó, độ đọc chữ, thiết lập hiển thị và mở lại hồ sơ. Kiểm thử tự động điều khiển tiến trình nhanh để bao phủ hai kết quả. Chưa có xác nhận chơi tay trọn lượt hoặc trên nhiều cấu hình.
4. Xác nhận tên nhà phát hành, mã ứng dụng, số phiên bản và chính sách đóng gói trước khi phát hành. Giữ nguyên DefaultCompany và định danh mẫu hiện tại để tránh đổi đường dẫn lưu khi chưa có kế hoạch di chuyển. Tài liệu thiết kế và ảnh so sánh nội bộ chỉ dùng trong QA.
