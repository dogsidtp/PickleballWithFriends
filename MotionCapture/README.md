## Bản Serve 3D

Bản này thay riêng serve.json bằng chuyển động từ MP4 Ben Johns do người dùng cung cấp. Tệp lưu ở MotionCapture/Johns/serve.json. Bản tổng hợp trước đó vẫn nằm trong defaults/serve.json. Công cụ ImportMotion.cmd bây giờ cập nhật bản chính Builds/PickleballMatchpoint.exe, bản Serve 3D và dự án Unity, giữ nguyên bản MatchpointCapture đã build.

Nguồn 1920 × 1080, 30 FPS. Khung 1522 ứng với khoảng 50,73 giây. Các khung trong keyframes.npy đã loại đoạn dừng hình của video phân tích. extract_serve.py nhận đường dẫn video làm đối số, lấy vùng ảnh của người giao và ghi 52 mẫu trong serve_source.npz. Chạy fit_serve.py để chuyển sang 30 mẫu có điểm chạm tại mẫu số 15, đánh số từ 0. Các đường cong vai, tay và trọng tâm được hiệu chỉnh theo bộ xương game. Độ sâu là ước lượng từ một góc máy. Vợt và điểm chạm do IK điều chỉnh.
# Matchpoint Capture

Mở ImportMotion.cmd trong thư mục Game để nhập một cú đánh. Dữ liệu được tính cục bộ. Công cụ cần môi trường .mocap và tệp MotionCapture/pose.task đã cài trên máy.

1. Chọn clip MP4, MOV hoặc AVI. Quay một người thuận tay phải, thấy đủ vai, cổ tay và hai chân. Tránh đổi góc máy. Mỗi cú cần ít nhất nửa giây trước và sau lúc chạm bóng ở tốc độ thật.
2. Dùng thanh trượt và phím mũi tên để tìm khung vợt chạm bóng.
3. Chọn serve (giao bóng), forehand (thuận tay), backhand (trái tay), dink, volley, smash, slice hoặc lob. Chỉ chọn Lật ngang khi hình đã bị phản chiếu.
4. Với video tốc độ thật, chọn 1. Với bản quay chậm 0,25× chọn 4. Đoạn chậm phải giữ cùng tốc độ suốt cửa sổ phân tích.
5. Nhấn nút trích chuyển động rồi chờ thông báo. Mở lại bản MatchpointServe3D.

Công cụ thay một loại cú đánh mỗi lần, sao lưu dữ liệu cũ ở MotionCapture/backup. Muốn khôi phục chuyển động mặc định, sao chép các tệp tương ứng từ MotionCapture/defaults vào cả ba thư mục bên dưới. Với loại chưa có mẫu mặc định, chuyển tệp tùy chỉnh ra ngoài thư mục để dùng lại IK.

- PickleballUnity/Assets/StreamingAssets/Mocap
- Builds/PickleballMatchpoint_Data/StreamingAssets/Mocap
- Builds/MatchpointServe3D/PickleballMatchpoint_Data/StreamingAssets/Mocap

## Dữ liệu và giới hạn

Các mẫu mặc định là trung vị theo thời gian của 47 chuỗi tọa độ MoveNet 2D từ [Blaker-Space/Pickleball-Shot-Classifier](https://github.com/Blaker-Space/Pickleball-Shot-Classifier/tree/main/pickleball_shots). Gồm 20 thuận tay, 13 trái tay và 14 giao bóng. Chạy .mocap/Scripts/python.exe MotionCapture/capture.py --aggregate --out MotionCapture/defaults để tạo lại từ samples. Kiểm tra quyền sử dụng nguồn dữ liệu trước khi phát hành thương mại.

Video riêng dùng mô hình [MediaPipe Pose Landmarker Full](https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_full/float16/1/pose_landmarker_full.task). Camera đơn chỉ ước lượng độ sâu. Cổ tay, khuỷu, vai, độ rộng đầu gối và trọng tâm điều chỉnh tư thế. Hướng mặt vợt, vị trí chạm bóng và đặt chân vẫn do game điều khiển. Không nhận dạng danh tính hay tự phát hiện lúc chạm bóng.

MotionCapture/test.avi là mẫu kiểm tra kỹ thuật từ ảnh Unity. Không đưa tệp trong test-output vào game.


