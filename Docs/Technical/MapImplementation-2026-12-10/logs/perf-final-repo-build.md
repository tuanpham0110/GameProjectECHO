# Đo hiệu năng Office_Level01

- Thời điểm: 2026-12-10 18:26
- Biến thể: không (cấu hình phát hành)
- Màn hình: 1920×1080, cửa sổ, vSync tắt
- GPU: NVIDIA GeForce GTX 1650 (Direct3D11, 3962 MB)
- CPU: Intel(R) Core(TM) i5-10300H CPU @ 2.50GHz (8 luồng), RAM 16177 MB
- Chất lượng: PC, FrameTimingManager: bật, GPU Resident Drawer: InstancedDrawing
- Renderer bật: 6603, đổ bóng: 6582

## Góc nhìn cố định (Hunter đứng yên)

| Vị trí | Hướng | FPS | TB (ms) | p95 (ms) | Tối đa (ms) | CPU main | CPU render | GPU | Batches | SetPass | Tam giác | Shadow casters |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Sảnh lễ tân (Player Spawn) | Bắc | 89 | 11.3 | 12.4 | 18.5 | 3.7 | 3.2 | 11.1 | 3,933 | 62 | 3,039,653 | 978 |
| Sảnh lễ tân (Player Spawn) | Đông | 103 | 9.7 | 11.4 | 21.8 | 3.8 | 1.5 | 9.5 | 2,161 | 69 | 2,214,434 | 1,577 |
| Sảnh lễ tân (Player Spawn) | Nam | 113 | 8.9 | 12.6 | 15.7 | 4.9 | 1.3 | 8.6 | 383 | 45 | 312,998 | 225 |
| Sảnh lễ tân (Player Spawn) | Tây | 137 | 7.3 | 9.0 | 10.2 | 2.0 | 0.4 | 7.2 | 136 | 38 | 58,267 | n/a |
| Phòng server (giữa hai dãy rack) | Bắc | 76 | 13.1 | 15.2 | 15.7 | 2.7 | 1.4 | 13.0 | 2,034 | 54 | 3,205,922 | 1,057 |
| Phòng server (giữa hai dãy rack) | Đông | 121 | 8.2 | 9.7 | 11.5 | 2.4 | 0.5 | 8.1 | 210 | 41 | 204,495 | 80 |
| Phòng server (giữa hai dãy rack) | Nam | 92 | 10.9 | 16.1 | 22.6 | 4.4 | 1.5 | 10.7 | 1,435 | 65 | 1,259,516 | 1,042 |
| Phòng server (giữa hai dãy rack) | Tây | 87 | 11.5 | 13.1 | 30.2 | 3.8 | 2.5 | 11.4 | 2,895 | 74 | 2,850,806 | 1,251 |
| Data Relay (đủ dữ liệu) | Đông nam | 120 | 8.3 | 10.0 | 12.7 | 3.2 | 0.7 | 8.2 | 676 | 54 | 526,613 | 499 |
| Data Relay (đủ dữ liệu) | Tây nam | 94 | 10.6 | 12.0 | 13.2 | 3.4 | 1.3 | 10.5 | 1,871 | 70 | 1,963,066 | 1,398 |
| Data Relay (đủ dữ liệu) | Tây bắc | 71 | 14.1 | 16.5 | 26.3 | 5.0 | 4.0 | 13.9 | 5,142 | 72 | 4,732,032 | 1,782 |
| Data Relay (đủ dữ liệu) | Đông bắc | 105 | 9.6 | 13.3 | 15.8 | 5.6 | 1.3 | 9.2 | 395 | 50 | 413,840 | 248 |

- Sảnh lễ tân (Player Spawn) (4 hướng): 110 FPS, 9.1 ms TB, p95 12.3 ms, tối đa 21.8 ms; CPU main 3.5, render 1.4, GPU 8.9 ms; batches TB 1,434.
- Phòng server (giữa hai dãy rack) (4 hướng): 94 FPS, 10.6 ms TB, p95 14.9 ms, tối đa 30.2 ms; CPU main 3.3, render 1.4, GPU 10.5 ms; batches TB 1,499.
- Data Relay (đủ dữ liệu) (4 hướng): 98 FPS, 10.3 ms TB, p95 14.6 ms, tối đa 26.3 ms; CPU main 4.2, render 1.6, GPU 10.1 ms; batches TB 1,703.

## Hết tuyến 2 vòng, giữ Lockdown, Hunter đuổi nhưng không bắt

- Hết tuyến: 95 FPS, 10.5 ms TB, p95 13.6 ms, tối đa 23.4 ms; CPU main 3.8, render 1.4, GPU 10.3 ms; batches TB 1,477.
- 6891 khung trong 72 s; khung > 25 ms: 0, > 33 ms: 0, > 50 ms: 0; p99 16.3 ms. Quãng đường 360 m, tới 16/16 điểm, Hunter đuổi 23 lần, bị bắt 0 lần, mở 2 cửa.
- 5 khung nặng nhất: 23.4 ms (main 4.5, render 1.6, GPU 9.2); 22.6 ms (main 3.4, render 1.7, GPU 11.9); 22.4 ms (main 3.4, render 0.9, GPU 10.8); 21.9 ms (main 4.2, render 4.4, GPU 11.7); 21.4 ms (main 3.8, render 1.3, GPU 10.5).
- Cấp Hunter thấp nhất trong lúc đo: 4 (Lockdown suốt lượt); Hunter ở trạng thái Chase 74% thời gian; áp sát trong tầm bắt 18 lần (không bắt); bỏ qua 0 điểm do kẹt.

| Chặng | Từ → tới | Thời gian (s) | TB (ms) | p95 (ms) | Tối đa (ms) | Khung > 25 ms | GPU TB | Batches TB | Hunter cách TB (m) | Hunter Chase |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | (23; -27) → (5; -41) | 4.3 | 11.0 | 17.3 | 23.4 | 0 | 10.8 | 1,572 | 18.5 | 0% |
| 2 | (5; -41) → (-12; -38) | 3.4 | 9.2 | 12.6 | 15.5 | 0 | 8.9 | 491 | 21.2 | 0% |
| 3 | (-12; -38) → (-11; -12) | 12.0 | 10.7 | 13.5 | 22.4 | 0 | 10.5 | 1,534 | 3.3 | 79% |
| 4 | (-11; -12) → (-9.5; 5) | 5.3 | 9.7 | 12.6 | 14.3 | 0 | 9.6 | 1,446 | 0.9 | 99% |
| 5 | (-9.5; 5) → (10; -1) | 5.1 | 10.6 | 13.8 | 16.6 | 0 | 10.5 | 2,218 | 2.9 | 60% |
| 6 | (10; -1) → (15; -9) | 1.9 | 11.7 | 13.9 | 14.3 | 0 | 11.6 | 2,034 | 1.3 | 87% |
| 7 | (15; -9) → (22; -20) | 2.8 | 11.1 | 14.2 | 20.3 | 0 | 10.9 | 1,014 | 0.9 | 97% |
| 8 | (22; -20) → (23; -27) | 1.3 | 11.8 | 15.0 | 18.3 | 0 | 11.6 | 1,114 | 1.4 | 93% |
| 9 | (23; -27) → (5; -41) | 4.4 | 11.2 | 13.3 | 18.5 | 0 | 11.1 | 1,497 | 0.7 | 100% |
| 10 | (5; -41) → (-12; -38) | 3.4 | 9.5 | 12.0 | 14.6 | 0 | 9.3 | 510 | 0.7 | 100% |
| 11 | (-12; -38) → (-11; -12) | 12.0 | 10.4 | 13.8 | 21.9 | 0 | 10.2 | 1,524 | 2.5 | 79% |
| 12 | (-11; -12) → (-9.5; 5) | 5.3 | 9.8 | 12.6 | 14.6 | 0 | 9.7 | 1,449 | 1.2 | 100% |
| 13 | (-9.5; 5) → (10; -1) | 5.1 | 10.5 | 13.5 | 20.6 | 0 | 10.4 | 2,229 | 3.8 | 51% |
| 14 | (10; -1) → (15; -9) | 1.9 | 11.5 | 13.9 | 21.1 | 0 | 11.3 | 2,038 | 2.3 | 76% |
| 15 | (15; -9) → (22; -20) | 2.8 | 10.9 | 13.6 | 15.0 | 0 | 10.8 | 1,005 | 1.1 | 95% |
| 16 | (22; -20) → (23; -27) | 1.3 | 11.6 | 14.0 | 14.9 | 0 | 11.5 | 1,123 | 1.6 | 100% |

## Chạy 60 s theo luật thật (có bắt, hồi sinh, mất dữ liệu)

- Vòng chạy: 99 FPS, 10.1 ms TB, p95 13.5 ms, tối đa 33.2 ms; CPU main 3.6, render 1.5, GPU 9.8 ms; batches TB 1,647.
- 5967 khung trong 60 s; khung > 25 ms: 7, > 33 ms: 0, > 50 ms: 0; p99 16.2 ms. Quãng đường 226 m, tới 8/8 điểm, Hunter đuổi 5 lần, bị bắt 3 lần, mở 0 cửa.
- 5 khung nặng nhất: 33.2 ms (main 5.3, render 3.6, GPU 10.5); 30.4 ms (main 5.9, render 3.8, GPU 0.0); 28.0 ms (main 3.6, render 1.3, GPU 0.0); 26.8 ms (main 3.9, render 4.3, GPU 13.0); 26.7 ms (main 4.5, render 1.2, GPU 0.0).
