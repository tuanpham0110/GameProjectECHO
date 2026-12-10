# Đo hiệu năng Office_Level01

- Thời điểm: 2026-12-10 18:04
- Biến thể: không (cấu hình phát hành)
- Màn hình: 1920×1080, cửa sổ, vSync tắt
- GPU: NVIDIA GeForce GTX 1650 (Direct3D11, 3962 MB)
- CPU: Intel(R) Core(TM) i5-10300H CPU @ 2.50GHz (8 luồng), RAM 16177 MB
- Chất lượng: PC, FrameTimingManager: bật, GPU Resident Drawer: InstancedDrawing
- Renderer bật: 6603, đổ bóng: 6582

## Góc nhìn cố định (Hunter đứng yên)

| Vị trí | Hướng | FPS | TB (ms) | p95 (ms) | Tối đa (ms) | CPU main | CPU render | GPU | Batches | SetPass | Tam giác | Shadow casters |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Sảnh lễ tân (Player Spawn) | Bắc | 91 | 11.0 | 12.5 | 19.1 | 3.8 | 3.2 | 10.9 | 3,933 | 62 | 3,039,653 | 978 |
| Sảnh lễ tân (Player Spawn) | Đông | 110 | 9.1 | 10.5 | 10.8 | 3.1 | 1.3 | 9.0 | 2,161 | 69 | 2,214,434 | 1,577 |
| Sảnh lễ tân (Player Spawn) | Nam | 122 | 8.2 | 10.9 | 11.7 | 2.4 | 0.6 | 8.1 | 383 | 45 | 312,998 | 225 |
| Sảnh lễ tân (Player Spawn) | Tây | 137 | 7.3 | 9.7 | 19.8 | 2.0 | 0.4 | 7.2 | 136 | 38 | 58,267 | n/a |
| Phòng server (giữa hai dãy rack) | Bắc | 75 | 13.3 | 15.6 | 16.6 | 3.1 | 1.7 | 13.2 | 2,034 | 54 | 3,205,922 | 1,057 |
| Phòng server (giữa hai dãy rack) | Đông | 120 | 8.3 | 10.9 | 11.4 | 2.3 | 0.5 | 8.1 | 210 | 41 | 204,495 | 80 |
| Phòng server (giữa hai dãy rack) | Nam | 100 | 10.0 | 12.4 | 13.4 | 2.9 | 0.9 | 9.9 | 1,435 | 65 | 1,259,516 | 1,042 |
| Phòng server (giữa hai dãy rack) | Tây | 93 | 10.8 | 12.2 | 13.5 | 3.3 | 2.3 | 10.7 | 2,895 | 74 | 2,850,806 | 1,251 |
| Data Relay (đủ dữ liệu) | Đông nam | 123 | 8.2 | 10.0 | 10.6 | 3.0 | 0.7 | 8.0 | 676 | 54 | 526,612 | 499 |
| Data Relay (đủ dữ liệu) | Tây nam | 100 | 10.0 | 11.9 | 14.1 | 3.3 | 1.3 | 9.9 | 1,871 | 70 | 1,963,066 | 1,398 |
| Data Relay (đủ dữ liệu) | Tây bắc | 76 | 13.2 | 14.5 | 15.6 | 4.6 | 3.8 | 13.1 | 5,142 | 72 | 4,732,031 | 1,782 |
| Data Relay (đủ dữ liệu) | Đông bắc | 108 | 9.2 | 12.2 | 12.9 | 2.7 | 0.6 | 9.1 | 395 | 50 | 413,840 | 248 |

- Sảnh lễ tân (Player Spawn) (4 hướng): 115 FPS, 8.7 ms TB, p95 11.7 ms, tối đa 19.8 ms; CPU main 2.7, render 1.2, GPU 8.6 ms; batches TB 1,436.
- Phòng server (giữa hai dãy rack) (4 hướng): 97 FPS, 10.3 ms TB, p95 15.1 ms, tối đa 16.6 ms; CPU main 2.9, render 1.3, GPU 10.2 ms; batches TB 1,521.
- Data Relay (đủ dữ liệu) (4 hướng): 102 FPS, 9.8 ms TB, p95 13.6 ms, tối đa 15.6 ms; CPU main 3.3, render 1.4, GPU 9.7 ms; batches TB 1,728.

## Hết tuyến 2 vòng, giữ Lockdown, Hunter đuổi nhưng không bắt

- Hết tuyến: 99 FPS, 10.1 ms TB, p95 13.2 ms, tối đa 26.1 ms; CPU main 3.4, render 1.3, GPU 10.0 ms; batches TB 1,468.
- 7128 khung trong 72 s; khung > 25 ms: 1, > 33 ms: 0, > 50 ms: 0; p99 14.9 ms. Quãng đường 360 m, tới 16/16 điểm, Hunter đuổi 22 lần, bị bắt 0 lần, mở 2 cửa.
- 5 khung nặng nhất: 26.1 ms (main 4.1, render 3.6, GPU 17.7); 22.1 ms (main 4.1, render 2.8, GPU 16.4); 21.1 ms (main 3.9, render 3.0, GPU 11.7); 20.3 ms (main 5.1, render 2.0, GPU 12.0); 18.7 ms (main 3.7, render 4.5, GPU 21.1).
- Cấp Hunter thấp nhất trong lúc đo: 4 (Lockdown suốt lượt); Hunter ở trạng thái Chase 74% thời gian; áp sát trong tầm bắt 20 lần (không bắt); bỏ qua 0 điểm do kẹt.

| Chặng | Từ → tới | Thời gian (s) | TB (ms) | p95 (ms) | Tối đa (ms) | Khung > 25 ms | GPU TB | Batches TB | Hunter cách TB (m) | Hunter Chase |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | (23; -27) → (5; -41) | 4.3 | 9.7 | 11.5 | 16.4 | 0 | 9.6 | 1,569 | 18.5 | 0% |
| 2 | (5; -41) → (-12; -38) | 3.4 | 8.6 | 11.0 | 11.8 | 0 | 8.4 | 492 | 21.3 | 0% |
| 3 | (-12; -38) → (-11; -12) | 12.0 | 10.4 | 13.2 | 18.1 | 0 | 10.2 | 1,543 | 3.4 | 78% |
| 4 | (-11; -12) → (-9.5; 5) | 5.3 | 9.4 | 12.5 | 14.8 | 0 | 9.3 | 1,441 | 1.3 | 94% |
| 5 | (-9.5; 5) → (10; -1) | 5.1 | 10.8 | 15.0 | 26.1 | 1 | 10.7 | 2,173 | 3.3 | 50% |
| 6 | (10; -1) → (15; -9) | 1.9 | 11.2 | 13.9 | 14.9 | 0 | 11.1 | 2,041 | 2.8 | 82% |
| 7 | (15; -9) → (22; -20) | 2.8 | 10.2 | 12.5 | 14.3 | 0 | 10.0 | 1,013 | 1.0 | 98% |
| 8 | (22; -20) → (23; -27) | 1.4 | 10.9 | 12.9 | 13.8 | 0 | 10.7 | 1,120 | 1.3 | 100% |
| 9 | (23; -27) → (5; -41) | 4.4 | 10.7 | 12.8 | 15.0 | 0 | 10.6 | 1,497 | 0.7 | 100% |
| 10 | (5; -41) → (-12; -38) | 3.4 | 9.3 | 12.0 | 13.4 | 0 | 9.1 | 510 | 0.7 | 100% |
| 11 | (-12; -38) → (-11; -12) | 12.0 | 10.3 | 13.5 | 16.2 | 0 | 10.2 | 1,534 | 1.8 | 86% |
| 12 | (-11; -12) → (-9.5; 5) | 5.3 | 9.4 | 12.3 | 15.4 | 0 | 9.2 | 1,447 | 0.9 | 100% |
| 13 | (-9.5; 5) → (10; -1) | 5.1 | 10.6 | 14.3 | 17.4 | 0 | 10.5 | 2,197 | 3.4 | 52% |
| 14 | (10; -1) → (15; -9) | 1.9 | 11.0 | 13.7 | 16.5 | 0 | 10.8 | 2,047 | 3.6 | 76% |
| 15 | (15; -9) → (22; -20) | 2.8 | 10.4 | 13.2 | 20.3 | 0 | 10.2 | 993 | 1.4 | 93% |
| 16 | (22; -20) → (23; -27) | 1.3 | 11.3 | 13.4 | 13.8 | 0 | 11.2 | 1,116 | 1.5 | 91% |

## Chạy 60 s theo luật thật (có bắt, hồi sinh, mất dữ liệu)

- Vòng chạy: 106 FPS, 9.4 ms TB, p95 12.8 ms, tối đa 30.1 ms; CPU main 4.0, render 1.4, GPU 9.2 ms; batches TB 1,464.
- 6362 khung trong 60 s; khung > 25 ms: 1, > 33 ms: 0, > 50 ms: 0; p99 16.4 ms. Quãng đường 238 m, tới 2/8 điểm, Hunter đuổi 8 lần, bị bắt 10 lần, mở 0 cửa.
- 5 khung nặng nhất: 30.1 ms (main 3.7, render 1.0, GPU 11.5); 23.2 ms (main 3.3, render 1.6, GPU 7.7); 23.1 ms (main 2.9, render 1.3, GPU 7.4); 22.7 ms (main 4.1, render 2.6, GPU 12.7); 22.6 ms (main 6.5, render 3.4, GPU 12.9).
