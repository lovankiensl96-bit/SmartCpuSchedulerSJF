# Smart CPU Scheduler — SJF (WinForms)

Bản rút gọn của Smart CPU Scheduler: chỉ còn thuật toán **Shortest Job First (SJF, không ngắt quãng)**.

Yêu cầu: Windows + .NET SDK 10 (project nhắm tới `net10.0-windows7.0`).

    dotnet run

Hoặc mở `SmartCpuSchedulerSJF.csproj` bằng Visual Studio rồi nhấn F5.

## Bố cục

- **Control panel**: chọn thuật toán, tốc độ; Sample / Random / Clear all.
- **Processes**: bảng PID – Arrival – Burst; Add process / Remove selected.
- **Live CPU**: chip CPU, hàng đợi sẵn sàng, các tiến trình đã xong.
- **Gantt chart**: biểu đồ + thanh điều khiển Play / Pause / Stop / Step / Run all.
- **Results**: Avg waiting, Avg turnaround, Avg response, CPU utilization và bảng kết quả.
- Nút ở tiêu đề: About, Default, Text color, Export CSV, Dark/Light mode (mặc định nền trắng).

## Mã nguồn

- `Scheduler.cs`  : thuật toán SJF
- `Theme.cs`      : bảng màu Light (mặc định) và Dark
- `Controls.cs`   : control tự vẽ (Card, LuxButton, StatCard, GanttPanel, CpuView, ShimmerLine)
- `MainForm.cs`   : giao diện chính, bộ phát hoạt hình, hộp About (sửa nội dung ở mảng `AboutLines`)

## Tính năng bổ sung

- **Waiting vs Turnaround**: biểu đồ cột cạnh bảng Results, cột mọc lên khi tiến trình hoàn thành.
- **Gantt**: thước chia vạch theo đơn vị thời gian, rê chuột vào thanh để xem Start/End.
- **Live CPU**: dòng trạng thái (tiến trình đang chạy, số đơn vị còn lại) và thanh tiến độ toàn bộ mô phỏng.
- **Phím tắt**: Space = Play/Pause, → = Step, Home = Stop, End = Run all.
- Thuật ngữ tiếng Anh có nghĩa tiếng Việt nhỏ trong ngoặc; mỗi thẻ có màu nhấn riêng.
- Thanh trạng thái ở đáy cửa sổ, icon trên các nút điều khiển, dòng **Average** đủ 6 cột trong bảng Results.

## Cập nhật v5

- **Sửa bảng Results**: dòng *Average* tách ra thành thanh cố định dưới bảng (luôn thấy, thẳng cột, không bị cắt chữ "Average (TB)"); cột PID rộng hơn; tiêu đề cột tự thu nhỏ chữ nếu cột hẹp; khối chính cao hơn để đủ chỗ cho 6 tiến trình.
- **Hoạt hình mới**: nút rê chuột đổi màu mượt; thanh Gantt "bật lên", có quầng sáng + vệt sáng khi đang chạy, nhãn hiện dần, đầu đọc có chấm; hàng đợi sẵn sàng trượt vào/dồn chỗ; chip "Finished" nảy lên; cột biểu đồ mọc có easing; ô kết quả hiện "—" rồi sáng dần khi tiến trình xong; Step / Run all / Stop chạy mượt thay vì nhảy tức thì; cửa sổ hiện dần khi mở.
- **Bảng so sánh thuật toán** (thẻ mới ở cuối trang): FCFS – SJF – SRTF trên cùng bộ tiến trình, gồm Avg waiting / turnaround / response, CPU utilization, Context switches; ô tốt nhất được tô xanh kèm ★; mỗi thuật toán có dòng thời gian chạy cùng nhịp với Gantt chính; dòng kết luận ở dưới.
- `Scheduler.cs` có thêm `RunFcfs` và `RunSrtf`.
- **Hộp About 3 tab** (Giới thiệu / Thuật toán / Nhóm thực hiện): kích thước cố định, không còn bị cắt chữ. Tab "Nhóm thực hiện" hiển thị ảnh tròn từng thành viên từ thư mục `members/` (xem `members/README.txt`); chưa có ảnh thì hiện chữ cái đầu. Phiên bản hiển thị đổi ở hằng `AppVersion` trong `MainForm.cs`.
