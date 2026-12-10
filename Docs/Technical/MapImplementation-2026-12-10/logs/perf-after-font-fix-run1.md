# Đo hiệu năng Office_Level01

- Thời điểm: 2026-12-10 18:01
- Biến thể: không (cấu hình phát hành)
- Màn hình: 1920×1080, cửa sổ, vSync tắt
- GPU: NVIDIA GeForce GTX 1650 (Direct3D11, 3962 MB)
- CPU: Intel(R) Core(TM) i5-10300H CPU @ 2.50GHz (8 luồng), RAM 16177 MB
- Chất lượng: PC, FrameTimingManager: bật, GPU Resident Drawer: InstancedDrawing
- Renderer bật: 6603, đổ bóng: 6582

## Góc nhìn cố định (Hunter đứng yên)

| Vị trí | Hướng | FPS | TB (ms) | p95 (ms) | Tối đa (ms) | CPU main | CPU render | GPU | Batches | SetPass | Tam giác | Shadow casters |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Sảnh lễ tân (Player Spawn) | Bắc | 85 | 11.8 | 14.6 | 23.6 | 3.9 | 3.4 | 11.7 | 3,933 | 62 | 3,039,653 | 978 |
| Sảnh lễ tân (Player Spawn) | Đông | 107 | 9.3 | 10.6 | 15.7 | 2.9 | 1.2 | 9.2 | 2,161 | 69 | 2,214,434 | 1,577 |
| Sảnh lễ tân (Player Spawn) | Nam | 122 | 8.2 | 11.0 | 11.8 | 2.4 | 0.6 | 8.0 | 383 | 45 | 312,998 | 225 |
| Sảnh lễ tân (Player Spawn) | Tây | 137 | 7.3 | 9.8 | 10.3 | 2.0 | 0.4 | 7.2 | 136 | 38 | 58,267 | n/a |
| Phòng server (giữa hai dãy rack) | Bắc | 75 | 13.4 | 15.6 | 26.3 | 2.6 | 1.4 | 13.2 | 2,034 | 54 | 3,205,922 | 1,057 |
| Phòng server (giữa hai dãy rack) | Đông | 132 | 7.6 | 10.5 | 11.0 | 2.2 | 0.5 | 7.5 | 210 | 41 | 204,495 | 80 |
| Phòng server (giữa hai dãy rack) | Nam | 96 | 10.4 | 12.6 | 15.2 | 3.0 | 1.0 | 10.2 | 1,435 | 65 | 1,259,516 | 1,042 |
| Phòng server (giữa hai dãy rack) | Tây | 87 | 11.5 | 13.9 | 22.5 | 3.8 | 2.5 | 11.4 | 2,895 | 74 | 2,850,806 | 1,251 |
| Data Relay (đủ dữ liệu) | Đông nam | 122 | 8.2 | 9.9 | 10.9 | 2.9 | 0.7 | 8.1 | 676 | 54 | 526,613 | 499 |
| Data Relay (đủ dữ liệu) | Tây nam | 96 | 10.4 | 11.8 | 13.4 | 3.2 | 1.2 | 10.3 | 1,871 | 70 | 1,963,067 | 1,398 |
| Data Relay (đủ dữ liệu) | Tây bắc | 73 | 13.8 | 15.7 | 20.2 | 4.6 | 3.8 | 13.7 | 5,142 | 72 | 4,732,032 | 1,782 |
| Data Relay (đủ dữ liệu) | Đông bắc | 120 | 8.3 | 9.4 | 11.3 | 2.9 | 0.6 | 8.2 | 395 | 50 | 413,839 | 248 |

- Sảnh lễ tân (Player Spawn) (4 hướng): 113 FPS, 8.9 ms TB, p95 12.3 ms, tối đa 23.6 ms; CPU main 2.7, render 1.2, GPU 8.7 ms; batches TB 1,398.
- Phòng server (giữa hai dãy rack) (4 hướng): 97 FPS, 10.3 ms TB, p95 15.0 ms, tối đa 26.3 ms; CPU main 2.9, render 1.2, GPU 10.1 ms; batches TB 1,463.
- Data Relay (đủ dữ liệu) (4 hướng): 103 FPS, 9.7 ms TB, p95 14.2 ms, tối đa 20.2 ms; CPU main 3.3, render 1.3, GPU 9.6 ms; batches TB 1,660.

## Hết tuyến 2 vòng, giữ Lockdown, Hunter đuổi nhưng không bắt

- Hết tuyến: 96 FPS, 10.5 ms TB, p95 13.8 ms, tối đa 24.2 ms; CPU main 3.5, render 1.3, GPU 10.3 ms; batches TB 1,462.
- 6902 khung trong 72 s; khung > 25 ms: 0, > 33 ms: 0, > 50 ms: 0; p99 16.1 ms. Quãng đường 360 m, tới 16/16 điểm, Hunter đuổi 18 lần, bị bắt 0 lần, mở 2 cửa.
- 5 khung nặng nhất: 24.2 ms (main 3.5, render 1.0, GPU 9.1); 22.7 ms (main 3.9, render 2.7, GPU 11.1); 21.6 ms (main 3.2, render 1.9, GPU 10.6); 21.1 ms (main 4.0, render 2.1, GPU 11.4); 20.6 ms (main 3.9, render 1.7, GPU 11.4).
- Cấp Hunter thấp nhất trong lúc đo: 4 (Lockdown suốt lượt); Hunter ở trạng thái Chase 73% thời gian; áp sát trong tầm bắt 18 lần (không bắt); bỏ qua 0 điểm do kẹt.

| Chặng | Từ → tới | Thời gian (s) | TB (ms) | p95 (ms) | Tối đa (ms) | Khung > 25 ms | GPU TB | Batches TB | Hunter cách TB (m) | Hunter Chase |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | (23; -27) → (5; -41) | 4.3 | 10.4 | 13.4 | 24.2 | 0 | 10.2 | 1,567 | 26.4 | 0% |
| 2 | (5; -41) → (-12; -38) | 3.4 | 8.7 | 11.0 | 12.4 | 0 | 8.6 | 492 | 35.3 | 0% |
| 3 | (-12; -38) → (-11; -12) | 12.0 | 10.4 | 14.6 | 21.6 | 0 | 10.2 | 1,508 | 9.1 | 55% |
| 4 | (-11; -12) → (-9.5; 5) | 5.3 | 9.8 | 12.7 | 13.8 | 0 | 9.6 | 1,445 | 0.9 | 99% |
| 5 | (-9.5; 5) → (10; -1) | 5.1 | 10.9 | 15.2 | 18.5 | 0 | 10.8 | 2,168 | 2.7 | 59% |
| 6 | (10; -1) → (15; -9) | 1.9 | 11.7 | 13.8 | 14.2 | 0 | 11.5 | 2,023 | 1.4 | 87% |
| 7 | (15; -9) → (22; -20) | 2.8 | 10.5 | 13.0 | 14.3 | 0 | 10.4 | 998 | 0.9 | 97% |
| 8 | (22; -20) → (23; -27) | 1.3 | 11.2 | 13.3 | 17.0 | 0 | 11.0 | 1,127 | 1.3 | 100% |
| 9 | (23; -27) → (5; -41) | 4.4 | 11.1 | 13.1 | 20.3 | 0 | 11.0 | 1,505 | 0.7 | 100% |
| 10 | (5; -41) → (-12; -38) | 3.4 | 10.0 | 13.7 | 15.8 | 0 | 9.8 | 513 | 0.7 | 100% |
| 11 | (-12; -38) → (-11; -12) | 12.0 | 10.8 | 13.5 | 17.1 | 0 | 10.7 | 1,529 | 1.2 | 92% |
| 12 | (-11; -12) → (-9.5; 5) | 5.3 | 9.7 | 12.7 | 14.2 | 0 | 9.6 | 1,460 | 0.9 | 99% |
| 13 | (-9.5; 5) → (10; -1) | 5.1 | 11.0 | 15.5 | 18.5 | 0 | 10.9 | 2,170 | 2.8 | 58% |
| 14 | (10; -1) → (15; -9) | 1.9 | 11.5 | 13.7 | 14.3 | 0 | 11.3 | 2,030 | 1.5 | 85% |
| 15 | (15; -9) → (22; -20) | 2.8 | 10.7 | 13.7 | 15.6 | 0 | 10.5 | 1,020 | 0.9 | 97% |
| 16 | (22; -20) → (23; -27) | 1.3 | 11.2 | 13.2 | 14.0 | 0 | 11.1 | 1,129 | 1.3 | 100% |

## Chạy 60 s theo luật thật (có bắt, hồi sinh, mất dữ liệu)

- Vòng chạy: 101 FPS, 9.9 ms TB, p95 13.2 ms, tối đa 22.6 ms; CPU main 3.5, render 1.6, GPU 9.8 ms; batches TB 1,800.
- 6034 khung trong 60 s; khung > 25 ms: 0, > 33 ms: 0, > 50 ms: 0; p99 15.0 ms. Quãng đường 222 m, tới 8/8 điểm, Hunter đuổi 7 lần, bị bắt 3 lần, mở 0 cửa.
- 5 khung nặng nhất: 22.6 ms (main 3.7, render 3.1, GPU 11.8); 20.6 ms (main 2.8, render 1.5, GPU 7.7); 20.5 ms (main 4.7, render 2.9, GPU 10.5); 20.4 ms (main 5.2, render 1.1, GPU 10.4); 19.4 ms (main 3.4, render 1.6, GPU 8.2).
