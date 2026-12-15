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
- Nút ở tiêu đề: Giới thiệu, Mặc định, Màu chữ, **Nhập file**, Xuất CSV, Chế độ sáng/tối (mặc định nền trắng).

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

## Cập nhật v8

- **Bỏ phần so sánh thuật toán** (FCFS / SRTF): ứng dụng chỉ còn SJF. Đã xóa `RunFcfs`, `RunSrtf`, `CompareView`.
- **Giảm hiệu ứng**: bỏ vệt sáng ở đầu trang, quầng sáng + vệt sáng trên thanh Gantt, quầng sáng quanh CPU, hiệu ứng nảy / trượt của hàng đợi và chip Finished, số đếm tăng dần, nút đổi màu mượt, cửa sổ hiện dần. **Giữ lại**: thanh Gantt mọc dần theo thời gian, đầu đọc, vòng tiến độ của CPU, thanh tiến độ tổng, cột biểu đồ mọc lên, Step / Run all / Stop chạy mượt.
- **Nút Nhập file** (Import, cạnh nút Xuất CSV): nhập tiến trình từ file.

### Định dạng file nhập

Mở file `.csv`, `.txt` hoặc `.tsv`, mỗi dòng một tiến trình:

    PID, Arrival, Burst
    P1, 0, 5
    P2, 1, 3

- Phân cách bằng dấu phẩy, chấm phẩy, Tab hoặc khoảng trắng; PID viết `P1` hay `1` đều được.
- Chỉ có 2 cột `Arrival, Burst` thì PID tự đánh số 1, 2, 3...
- Dòng trống, dòng bắt đầu bằng `#` hoặc `//`, dòng tiêu đề (không có số) và dòng `Average` được bỏ qua, nên file do **Export CSV** xuất ra Import lại được ngay.
- Kiểm tra dữ liệu: PID là số nguyên ≥ 1 và không trùng; Arrival ≥ 0; Burst ≥ 1; mỗi giá trị tối đa 1000; tối đa 50 tiến trình. Dòng lỗi được liệt kê kèm số dòng, người dùng chọn có nhập tiếp các dòng hợp lệ hay không.
- Import xong sẽ thay toàn bộ bảng Processes và tự chạy mô phỏng.
- File mẫu nằm trong thư mục `samples/`.

- **Việt hóa giao diện**: toàn bộ chữ trên giao diện là tiếng Việt, chỉ giữ tiếng Anh ở thuật ngữ chuyên ngành (CPU, SJF, Gantt, PID, Burst, TAT, Arrival, Waiting, Response) và tên ứng dụng Smart CPU Scheduler. File CSV xuất ra vẫn dùng tiêu đề tiếng Anh để Excel / công cụ khác đọc được.
