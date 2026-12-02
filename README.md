# PowaTool Media Downloader

**PowaTool - Multi-Platform Media Downloader** là ứng dụng desktop xây dựng trên nền tảng **C# WPF**, hỗ trợ tải video, trích xuất nhạc MP3, tải danh sách phát và tải hàng loạt từ YouTube cùng nhiều nền tảng phổ biến khác như TikTok, Facebook, X, Instagram, Bilibili, SoundCloud và rất nhiều. Giao diện được thiết kế theo phong cách hiện đại và hỗ trợ đầy đủ **song ngữ Tiếng Việt / Tiếng Anh** trên toàn bộ các thành phần.

### Tính năng chính

* **Đa dạng chế độ tải xuống:** Hỗ trợ tải video đơn lẻ hoặc danh sách phát (MP4), trích xuất nhạc MP3 chất lượng cao kèm nhúng ảnh bìa và metadata, tải video công khai hoặc video yêu cầu cookie trình duyệt / tệp `cookies.txt`, cũng như tải hàng loạt nhiều liên kết từ tệp `links.txt`.
* **Tùy chỉnh chất lượng & tiện ích video:** Cho phép chọn mức độ phân giải tối đa (cao nhất, 1080p, 720p, 480p) hoặc nhập mã luồng tùy chỉnh (`-F` kèm chức năng quét danh sách luồng), tùy chọn tải phụ đề Việt/Anh (`.srt`) và lọc đoạn quảng cáo bằng SponsorBlock.
* **Xem trước nội dung (Preview):** Quét danh sách video hoặc bài hát bên trong liên kết (hoặc `links.txt`), hiển thị số thứ tự, tiêu đề và thời lượng để người dùng tick chọn đúng các nội dung cần thiết trước khi đưa vào hàng chờ.
* **Bảng hàng chờ tải file (Download Queue):** Quản lý danh sách tải với các cột **STT**, **Tiêu đề**, **Loại nội dung**, **Trạng thái** và **Tiến trình tải file** trực quan, hỗ trợ thêm vào hàng chờ, tải ngay, xóa mục đã hoàn tất hoặc xóa toàn bộ.
* **Vị trí lưu tùy chỉnh & lưu trực tiếp:** Mặc định trỏ thẳng tới thư mục `Downloads` của tài khoản Windows hiện tại, xuất tệp trực tiếp vào thư mục đích và tự động ghi nhớ đường dẫn khi người dùng đổi sang thư mục khác.
* **Chế độ Sáng / Tối (Dark / Light Mode) & ghi nhớ cấu hình:** Chuyển đổi mượt mà giữa giao diện Tối và Sáng, đồng thời lưu trạng thái giao diện, ngôn ngữ và thư mục lưu vào tệp `config.json` cho các lần mở tiếp theo.
* **Tự động kiểm tra/cập nhật công cụ & điều khiển khung Log:** Tự động tải và cập nhật các thành phần phụ trợ (`yt-dlp.exe`, `ffmpeg.exe`, `ffprobe.exe`, `deno.exe`) khi cần thiết; khung nhật ký tiến trình mặc định ẩn lúc khởi động để giao diện gọn gàng, tự động mở khi bắt đầu tải và có nút ẩn/hiện bất cứ lúc nào.

### Cấu trúc tệp & cấu hình sinh ra khi chạy

* `config.json`: Lưu cấu hình ngôn ngữ (`Tiếng Việt` / `English`), giao diện (`Dark Mode` / `Light Mode`) và đường dẫn thư mục lưu file.
* `links.txt`: Chứa danh sách liên kết phục vụ chế độ tải hàng loạt (các dòng bắt đầu bằng `#` sẽ được bỏ qua tự động).
* `cookies.txt`: Tùy chọn đặt cùng thư mục ứng dụng nếu muốn dùng cookie thủ công thay vì lấy trực tiếp từ trình duyệt.
* `yt-dlp.exe`, `ffmpeg.exe`, `ffprobe.exe`, `deno.exe`: Các thành phần xử lý tải xuống, ghép luồng, chuyển đổi định dạng và hỗ trợ trích xuất dữ liệu.

### Những trang web mà yt-dlp hỗ trợ tải (tại GitHub của người phát triển)
https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md


