# Kế hoạch cải tiến chuyển động nhân vật

Mục tiêu chính là nhận ra forehand và backhand từ lúc lấy đà ở góc camera chơi thật. Khi bóng thấp, người chơi phải thấy chân chịu lực, thân xoay và vợt đi qua bóng liên tục.

## Bản game chính

Sửa trực tiếp mã nguồn trong `PickleballUnity/Assets`. Tất cả các giai đoạn dùng chung [bản Windows](Builds/MatchpointStrokes/PickleballMatchpoint.exe). Đóng game trước khi cập nhật tệp đang chạy. Trong Unity chọn **Matchpoint → Build Windows** hoặc chạy `-executeMethod CourtChecks.BuildWindows`. Dùng `-executeMethod StrokeCheck.Verify` để kiểm thử mà không ghi đè game. Lưu ảnh và số liệu trong `Reviews`.

## Kết quả giai đoạn 4

[Mở bản Windows](Builds/MatchpointStrokes/PickleballMatchpoint.exe) · [So sánh hai kỹ thuật](StrokeReview.html) · [Dữ liệu theo ca](Reviews/StrokeReview/cases.csv) · [Dữ liệu từng khung](Reviews/StrokeReview/frames.csv)

Chọn hai cú bất kỳ trong trình xem. Cả hai chạm bóng ở giây 0. Dùng phím mũi tên trái, phải để xem từng khung. Đổi giữa P1 và P2 để xem phím bấm tương ứng. Camera trong trận được cắt cận theo nhân vật. Góc chính diện và ngang giúp kiểm tra tay, chân và mặt vợt.

| Cặp cần phân biệt | Điểm nên quan sát |
|---|---|
| Block và volley | Block nhường vợt về gần ngực, volley đẩy ngắn ra trước. Góc ngang dễ thấy nhất. |
| Reset và speed-up | Reset hạ gối đỡ lực rồi mở vợt nâng bóng. Speed-up hạ vợt để bật nhanh chéo thân. |
| Dink và third-shot drop | Dink kết thúc cùng bên và ngắn. Drop lấy đà xa hơn, đưa bóng lên cao hơn. |
| Drive và topspin | Drive đi xuyên qua bóng. Topspin hạ đầu vợt sâu rồi quét lên dốc và cuộn ngang. |
| Slice và lob | Slice bắt đầu cao rồi cắt xuống. Lob mở vợt từ dưới, duỗi gối, kết thúc cao cùng bên. |
| Serve và trả giao | Serve có pha thả bóng bằng tay trái. Trả giao bằng drive dùng đà gọn, đưa vai và trọng tâm về trước. |
| Smash, Erne và ATP | Smash vươn qua đầu rồi khuỵu khi tiếp đất. Erne đứng ngoài biên, nghiêng vào sân chặn xuống. ATP hạ người và quét ngang ở tầm thấp ngoài cột. |

**Phạm vi kiểm tra**

- 336 lượt mô phỏng đạt yêu cầu, gồm 28 tổ hợp kỹ thuật và bên đánh, hai nhân vật, ba tốc độ 30/60/120 FPS và hai lượt mỗi tổ hợp. Lượt thứ hai đổi độ cao và độ lệch ngang, riêng giao bóng giữ điểm thả cố định. Tổng cộng 42.672 khung hình. Các bài này kiểm tra tạo dáng trên quỹ đạo cấp sẵn.
- Kiểm tra hướng vợt hoặc tư thế kết thúc theo từng cú, tiếp xúc trong 2 cm, trượt chân trụ trong 2 cm, xuyên sân trong 1 cm và về tư thế chờ. Với smash, kiểm tra riêng lúc bật và lúc cả hai chân tiếp đất. Với Erne, kiểm tra vị trí hai chân ngoài biên quanh thời điểm chạm.
- 30 lần chạm trong chuỗi block → speed-up → reset → volley → block, cách nhau khoảng 0,37 giây. Vận tốc đỉnh của tâm vợt trong chuỗi giảm từ 23,99 xuống 7,29 m/s sau khi nối tư thế chuyển tiếp.
- Đã chạy lại và đạt 108 ca drive, 84 ca kỹ thuật và 480 ca trả giao trong bộ kiểm tra trước. Không đổi luật, điều khiển hay cách phóng bóng. Bóng ngoài tầm với trong ca drive rộng vẫn cách vợt khoảng 29–30 cm.
- Khi xem [bộ A](Reviews/StrokeReview/blind0.jpg), [bộ B](Reviews/StrokeReview/blind1.jpg) và [bộ C](Reviews/StrokeReview/blind2.jpg), mình nhận diện đúng 15/15 chuỗi ảnh xáo trộn trước khi xem đáp án. Mỗi hàng có bốn thời điểm giống nhau, quay chính diện P2 phía thuận tay. Đây là tự đánh giá trên ảnh của người triển khai. Vị trí sân cũng cung cấp dấu hiệu. Chưa có thử nghiệm độc lập với người chơi trong trận.

Dùng Unity batch mode với `-executeMethod StrokeCheck.Check` để chạy phép đo, `StrokeCheck.Capture` để dựng ảnh hoặc `StrokeCheck.Build` để chạy cả kiểm tra tích hợp và xuất game Windows. Trình xem đọc 168 tệp JPG trong `Reviews/StrokeReview`. Các thư mục Builds và Reviews được Git bỏ qua.

## Kết quả giai đoạn 1–3

[Mở bản Windows](Builds/MatchpointStrokes/PickleballMatchpoint.exe) · [Xem chậm hai cú drive](MovementReview.html) · [Ảnh nhận diện](Reviews/DriveReview/after/recognition.jpg)

Bộ thử dùng hai nhân vật, hai hướng đánh, ba độ cao 0,36 / 0,84 / 1,22 m và ba trạng thái đứng, chạy ngang 2,65 m/s, phanh từ 4 m/s. Mỗi tổ hợp được thử ở 30, 60 và 120 FPS. Tổng cộng 108 ca, 9.180 khung hình mỗi lượt. Các ca này dùng chuyển động gốc và quỹ đạo bóng cấp trực tiếp cho bộ tạo dáng, tách biệt với thử điều khiển trong trận.

| Phép đo | Trước | Sau |
|---|---:|---:|
| Độ trượt ngang lớn nhất của mũi giày trụ | 12,92 cm | < 0,1 mm |
| Độ xuyên sân lớn nhất tại các điểm đo trên đế | 2,11 mm | < 0,1 mm |
| Khoảng cách lớn nhất từ tay trái đến vị trí nắm khi backhand chạm bóng | 5,79 cm | 0,01 cm |
| Độ thay đổi vận tốc vợt trung bình qua điểm chạm | 5,44 m/s | 1,89 m/s |
| Góc thay đổi lớn nhất của hướng gập gối giữa hai khung | 29,05° | 23,05° |

- Cả 108 ca đạt giới hạn kiểm thử. Tâm vợt cách điểm chạm dưới 0,1 mm ở cả hai phiên bản. Độ trượt đo tại điểm tựa mũi giày trong pha trụ. Độ xuyên đo ở mũi, gót và đáy giữa giày. Các phép đo này không bao phủ toàn bộ bề mặt lưới.
- Độ thay đổi vận tốc là độ lớn hiệu hai vectơ vận tốc lấy mẫu liền trước và sau điểm chạm. Mức trung bình sau chỉnh ở 30 / 60 / 120 FPS lần lượt là 3,174 / 1,816 / 0,691 m/s. Ở bản cuối, mình ưu tiên tránh khuỷu tay gập đột ngột khi đánh thấp.
- Mình nhận diện đúng 20/20 ảnh từ góc camera chia màn hình, cắt cận và xáo trộn ở 0,1 giây trước điểm chạm. Đây là đánh giá bằng mắt của người thực hiện, chưa có đánh giá độc lập từ người chơi.
- Đã thử thêm bóng sát thân, đổi hướng muộn và ra lệnh muộn. Ở ca ngoài tầm với, bóng cách trục người 1,31 m theo chiều ngang, tâm vợt hụt 29–30 cm. Giữ nguyên chiều dài xương, phạm vi đánh và luật bóng.
- Kiểm thử tích hợp qua 4 cú drive bằng bàn phím mô phỏng gồm nhấn sớm và muộn, 84 ca kỹ thuật, 480 ca trả giao, 6 ca giao bóng và 540 điểm đấu bot. Chưa thử tay trong trận thật.

### Cách kiểm tra lại

Mở `MovementReview.html` từ thư mục dự án. Giữ nguyên thư mục `Reviews/DriveReview/after` chứa ảnh. Trình xem phát mẫu ở 30 khung/giây cho cả ba tốc độ mô phỏng. Chọn góc chính diện hoặc ngang sẽ chuyển sang cú phanh đánh bóng ngang hông.

Trong Unity batch mode, dùng `-executeMethod MovementCheck.Verify` để kiểm thử, `DriveMatrix.Capture` để dựng lại các đoạn xem hoặc `MovementCheck.Build` để chạy cả hai và xuất bản Windows. Các thư mục Builds và Reviews được Git bỏ qua. Các file [trước](Reviews/DriveReview/before/cases.csv), [sau](Reviews/DriveReview/after/cases.csv), [từng khung hình](Reviews/DriveReview/after/frames.csv) và [ca đặc biệt](Reviews/DriveReview/after/edges.csv) nằm trên máy trong thư mục này.

## Mốc so sánh ban đầu

- Bản Windows hiện có trong `Builds/MatchpointStrokes`. Ảnh đối chiếu gồm [trước](drivesBefore.png) và [sau](drives.png).
- Theo `movementFinal.log`, bản này đạt 480/480 ca trả giao và 84/84 ca kỹ thuật. Sai lệch lớn nhất của nhóm kỹ thuật là 1,19 cm.
- Bài kiểm tra drive hiện có hai hướng bóng thấp ở 60 FPS. Ảnh chính diện cho thấy vợt kết thúc khác phía, nhưng chưa đánh giá được độ mượt giữa các khung hình hay khả năng nhận diện từ sau lưng.

## Thứ tự triển khai

### 1. P0 — Ghi lại tình huống chuẩn

- [x] Mở rộng `Assets/Editor/MovementCheck.cs` trong dự án Unity. Ghi cả hai nhân vật ở góc chơi thật, góc ngang và chính diện. Ẩn đường bóng khi kiểm tra khớp.
- [x] Thử 2 bên đánh × 3 độ cao (thấp, ngang hông, ngang ngực) × 3 trạng thái (đứng, chạy ngang, vừa phanh) × 2 nhân vật × 3 tốc độ khung hình (30, 60, 120 FPS). Dùng cùng quỹ đạo và đầu vào cho mỗi lần so sánh.
- [x] Ghi điểm chạm, độ trượt chân trụ, góc khuỷu và hướng mặt vợt theo từng khung hình. Tách các pha với bóng ngoài tầm với thành nhóm riêng.

Hoàn thành khi tái hiện được 108 ca drive trong tầm với và xem lại các ca lỗi ở tốc độ thường lẫn 0,25×.

### 2. P0 — Chỉnh chân trụ, đầu gối và trọng tâm

- [x] Trong `CourtMotion.cs`, phân biệt bước ngang ngắn, chạy đuổi bóng và bước phanh. Chọn chân trụ theo hướng di chuyển và phía đánh.
- [x] Giữ điểm tựa của giày trên sân trong pha chịu lực. Cho phép xoay quanh mũi chân khi nhấc gót. Hướng đầu gối theo bàn chân khi hạ thấp người.
- [x] Kiểm tra biến dạng lưới ở đầu gối, háng và vai trong `AthleteKit.cs`. Chỉ sửa trọng số da sau khi kiểm tra đường đi của xương.

Mục tiêu đề xuất là điểm tựa trượt tối đa 2 cm mỗi pha trụ, đế giày xuyên sân tối đa 1 cm và không có đầu gối đảo hướng đột ngột.

### 3. P0 — Làm rõ hai cú drive

- [x] Forehand dùng tay trái để giữ thăng bằng, hông mở trước vai, khuỷu phải còn độ gập lúc lấy đà, vợt kết thúc qua vai trái.
- [x] Backhand hai tay giữ tay trái trên cán tới sau điểm chạm. Điều chỉnh thời điểm thả tay theo tầm với, tránh kéo cánh tay xuyên ngực.
- [x] Ổn định lựa chọn bên đánh khi bóng sát giữa người. Thử bóng đổi hướng muộn và nhấn phím sát thời điểm chạm.
- [x] Kiểm tra chuyển tiếp giữa lấy đà, chạm bóng, vung theo và về tư thế chờ. So sánh vận tốc đầu vợt trước và sau điểm chạm để phát hiện giật khung.

Mục tiêu đề xuất là sai lệch tâm vợt tối đa 2 cm tại điểm tiếp xúc trong tầm với. Khi xem 20 đoạn ngẫu nhiên từ camera chơi, dừng trước điểm chạm 0,1 giây và thử nhận diện đúng ít nhất 18 đoạn. Ghi riêng kết quả đánh giá bằng mắt.

### 4. P1 — Mở rộng sang các cú đánh và tình huống khó

- [x] Nhóm gần lưới gồm dink, block, reset, volley và speed-up. Phân biệt pha đỡ giảm lực với pha đẩy nhanh bằng biên độ và tốc độ vợt.
- [x] Nhóm cuối sân gồm serve, trả giao, topspin, slice, lob và third-shot drop. Kiểm tra hướng mặt vợt, độ cao điểm kết thúc và bước hồi vị.
- [x] Nhóm đặc biệt gồm smash, Erne và ATP. Kiểm tra nhấc gót, tiếp đất, vị trí chân sát biên và vùng cấm vô-lê.
- [x] Với bóng ngoài tầm với, đo khoảng thiếu trước khi đề xuất thay đổi cơ chế hỗ trợ chạy hoặc phạm vi đánh. Giữ nguyên luật, điều khiển và đường bóng trong đợt chỉnh hoạt ảnh.

Hoàn thành khi mỗi nhóm có ảnh hoặc đoạn quay đối chiếu, qua các bài kiểm tra hiện có và không có lỗi rõ rệt khi đánh liên tiếp.

### 5. P1 — Kiểm thử trận thật và phát hành

- [ ] Chạy `MovementCheck.Verify` và đối chiếu với mốc ban đầu. Kiểm tra giao bóng của cả hai bên, trả giao, kỹ thuật và mô phỏng trận ở 30/60/120 FPS.
- [ ] Chơi thử với bot và hai người chia màn hình. Xem lại các pha đổi hướng nhanh, bóng sát thân, đánh liên tiếp và replay. Đo thời gian xử lý mỗi khung hình trên cùng máy.
- [ ] Cập nhật bản Windows trong thư mục chính. Lưu kết quả kiểm tra, ảnh trước/sau và danh sách tình huống còn lỗi.

### 6. P2 — Thử motion capture nếu chuyển động còn cứng

- [ ] Dùng một cặp forehand/backhand mẫu, chuyển chuyển động hông, vai và khuỷu sang nhân vật. Giữ bộ giải khớp cho điểm chạm và chân trụ.
- [ ] So sánh trên cùng bộ ca ở bước 1. Chỉ mở rộng nếu động tác dễ nhận diện hơn, không tăng lỗi tiếp xúc và không làm giảm hiệu năng đáng kể.
