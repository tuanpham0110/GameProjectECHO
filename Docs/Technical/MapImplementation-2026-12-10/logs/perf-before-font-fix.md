# Đo hiệu năng Office_Level01

- Thời điểm: 2026-12-10 17:05
- Biến thể: không (cấu hình phát hành)
- Màn hình: 1920×1080, cửa sổ, vSync tắt
- GPU: NVIDIA GeForce GTX 1650 (Direct3D11, 3962 MB)
- CPU: Intel(R) Core(TM) i5-10300H CPU @ 2.50GHz (8 luồng), RAM 16177 MB
- Chất lượng: PC, FrameTimingManager: bật, GPU Resident Drawer: InstancedDrawing
- Renderer bật: 6603, đổ bóng: 6582

## Góc nhìn cố định (Hunter đứng yên)

| Vị trí | Hướng | FPS | TB (ms) | p95 (ms) | Tối đa (ms) | CPU main | CPU render | GPU | Batches | SetPass | Tam giác | Shadow casters |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Sảnh lễ tân (Player Spawn) | Bắc | 89 | 11.2 | 12.4 | 17.9 | 3.6 | 3.2 | 11.1 | 3,933 | 62 | 3,039,653 | 978 |
| Sảnh lễ tân (Player Spawn) | Đông | 107 | 9.4 | 10.6 | 19.6 | 3.1 | 1.2 | 9.2 | 2,161 | 69 | 2,214,434 | 1,577 |
| Sảnh lễ tân (Player Spawn) | Nam | 122 | 8.2 | 10.5 | 11.4 | 2.4 | 0.6 | 8.1 | 383 | 45 | 312,998 | 225 |
| Sảnh lễ tân (Player Spawn) | Tây | 136 | 7.3 | 9.0 | 10.5 | 2.0 | 0.4 | 7.2 | 136 | 38 | 58,267 | n/a |
| Phòng server (giữa hai dãy rack) | Bắc | 71 | 14.0 | 16.6 | 17.1 | 2.7 | 1.4 | 13.9 | 2,034 | 54 | 3,205,922 | 1,057 |
| Phòng server (giữa hai dãy rack) | Đông | 134 | 7.5 | 10.3 | 11.1 | 2.2 | 0.5 | 7.3 | 210 | 41 | 204,495 | 80 |
| Phòng server (giữa hai dãy rack) | Nam | 96 | 10.4 | 12.1 | 13.2 | 3.0 | 1.0 | 10.3 | 1,435 | 65 | 1,259,516 | 1,042 |
| Phòng server (giữa hai dãy rack) | Tây | 86 | 11.6 | 12.8 | 20.8 | 3.4 | 2.3 | 11.5 | 2,895 | 74 | 2,850,806 | 1,251 |
| Data Relay (đủ dữ liệu) | Đông nam | 117 | 8.5 | 10.6 | 26.3 | 4.1 | 1.0 | 8.3 | 676 | 54 | 526,613 | 499 |
| Data Relay (đủ dữ liệu) | Tây nam | 95 | 10.5 | 11.8 | 13.0 | 3.3 | 1.3 | 10.4 | 1,871 | 70 | 1,963,066 | 1,398 |
| Data Relay (đủ dữ liệu) | Tây bắc | 70 | 14.4 | 15.9 | 20.2 | 4.9 | 4.0 | 14.2 | 5,142 | 72 | 4,732,032 | 1,782 |
| Data Relay (đủ dữ liệu) | Đông bắc | 109 | 9.2 | 13.0 | 16.1 | 5.3 | 1.2 | 8.8 | 395 | 50 | 413,839 | 248 |

- Sảnh lễ tân (Player Spawn) (4 hướng): 113 FPS, 8.8 ms TB, p95 11.9 ms, tối đa 19.6 ms; CPU main 2.7, render 1.2, GPU 8.7 ms; batches TB 1,426.
- Phòng server (giữa hai dãy rack) (4 hướng): 97 FPS, 10.3 ms TB, p95 15.3 ms, tối đa 20.8 ms; CPU main 2.8, render 1.2, GPU 10.2 ms; batches TB 1,446.
- Data Relay (đủ dữ liệu) (4 hướng): 98 FPS, 10.2 ms TB, p95 15.0 ms, tối đa 26.3 ms; CPU main 4.4, render 1.6, GPU 10.0 ms; batches TB 1,681.

## Hết tuyến 2 vòng, giữ Lockdown, Hunter đuổi nhưng không bắt

- Hết tuyến: 93 FPS, 10.7 ms TB, p95 13.9 ms, tối đa 428.8 ms; CPU main 3.8, render 1.4, GPU 10.4 ms; batches TB 1,462.
- 6764 khung trong 72 s; khung > 25 ms: 10, > 33 ms: 6, > 50 ms: 1; p99 17.1 ms. Quãng đường 360 m, tới 16/16 điểm, Hunter đuổi 18 lần, bị bắt 0 lần, mở 2 cửa.
- 5 khung nặng nhất: 428.8 ms (main 9.7, render 2.1, GPU 0.0); 46.9 ms (main 5.6, render 0.9, GPU 7.8); 45.7 ms (main 3.0, render 1.3, GPU 8.2); 40.7 ms (main 4.4, render 0.9, GPU 33.4); 33.5 ms (main 3.7, render 1.2, GPU 44.1).
- Cấp Hunter thấp nhất trong lúc đo: 4 (Lockdown suốt lượt); Hunter ở trạng thái Chase 77% thời gian; áp sát trong tầm bắt 18 lần (không bắt); bỏ qua 0 điểm do kẹt.

| Chặng | Từ → tới | Thời gian (s) | TB (ms) | p95 (ms) | Tối đa (ms) | Khung > 25 ms | GPU TB | Batches TB | Hunter cách TB (m) | Hunter Chase |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | (23; -27) → (5; -41) | 4.3 | 10.2 | 13.1 | 21.4 | 0 | 10.0 | 1,559 | 18.5 | 0% |
| 2 | (5; -41) → (-12; -38) | 3.4 | 8.7 | 11.2 | 13.7 | 0 | 8.5 | 493 | 21.2 | 0% |
| 3 | (-12; -38) → (-11; -12) | 12.1 | 11.4 | 14.0 | 428.8 | 8 | 10.8 | 1,549 | 3.1 | 79% |
| 4 | (-11; -12) → (-9.5; 5) | 5.3 | 10.0 | 13.4 | 23.5 | 0 | 9.8 | 1,444 | 0.9 | 99% |
| 5 | (-9.5; 5) → (10; -1) | 5.1 | 11.1 | 15.2 | 20.8 | 0 | 10.9 | 2,184 | 2.9 | 57% |
| 6 | (10; -1) → (15; -9) | 1.9 | 11.8 | 14.2 | 15.6 | 0 | 11.6 | 2,024 | 1.5 | 86% |
| 7 | (15; -9) → (22; -20) | 2.8 | 10.7 | 13.4 | 16.7 | 0 | 10.5 | 996 | 0.9 | 100% |
| 8 | (22; -20) → (23; -27) | 1.3 | 11.3 | 13.0 | 13.8 | 0 | 11.1 | 1,125 | 1.2 | 100% |
| 9 | (23; -27) → (5; -41) | 4.4 | 11.1 | 13.2 | 14.0 | 0 | 11.0 | 1,497 | 0.7 | 100% |
| 10 | (5; -41) → (-12; -38) | 3.4 | 9.7 | 12.6 | 14.1 | 0 | 9.5 | 510 | 0.7 | 100% |
| 11 | (-12; -38) → (-11; -12) | 12.0 | 10.9 | 13.6 | 31.6 | 1 | 10.7 | 1,522 | 1.1 | 94% |
| 12 | (-11; -12) → (-9.5; 5) | 5.3 | 10.0 | 13.4 | 24.8 | 0 | 9.8 | 1,456 | 0.9 | 98% |
| 13 | (-9.5; 5) → (10; -1) | 5.1 | 11.2 | 16.4 | 25.3 | 1 | 11.0 | 2,154 | 2.7 | 60% |
| 14 | (10; -1) → (15; -9) | 1.9 | 11.8 | 14.1 | 14.8 | 0 | 11.7 | 2,039 | 1.3 | 89% |
| 15 | (15; -9) → (22; -20) | 2.8 | 10.7 | 13.3 | 14.2 | 0 | 10.5 | 1,009 | 0.9 | 94% |
| 16 | (22; -20) → (23; -27) | 1.3 | 11.5 | 13.6 | 14.5 | 0 | 11.3 | 1,121 | 1.4 | 100% |

## Chạy 60 s theo luật thật (có bắt, hồi sinh, mất dữ liệu)

- Vòng chạy: 103 FPS, 9.7 ms TB, p95 12.1 ms, tối đa 27.9 ms; CPU main 3.6, render 1.2, GPU 9.5 ms; batches TB 1,450.
- 6183 khung trong 60 s; khung > 25 ms: 1, > 33 ms: 0, > 50 ms: 0; p99 14.3 ms. Quãng đường 238 m, tới 2/8 điểm, Hunter đuổi 7 lần, bị bắt 10 lần, mở 0 cửa.
- 5 khung nặng nhất: 27.9 ms (main 4.2, render 1.8, GPU 10.4); 21.9 ms (main 4.1, render 1.7, GPU 0.0); 21.7 ms (main 3.2, render 1.2, GPU 11.0); 20.5 ms (main 3.7, render 1.0, GPU 8.5); 20.4 ms (main 4.1, render 2.2, GPU 13.1).
