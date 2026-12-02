# # PowaTool_Downloader

**PowaTool - Multi-Platform Media Downloader** là ứng dụng desktop xây dựng trên C# WPF nhằm tải video, âm thanh MP3 và danh sách phát từ YouTube cùng nhiều nền tảng khác (TikTok, Facebook, X, Instagram, Bilibili, SoundCloud...), hỗ trợ đầy đủ **Tiếng Việt** và **Tiếng Anh**.

### Tính năng chính
* **Tải đơn lẻ, danh sách phát & hàng loạt:** Hỗ trợ tải video MP4 (tùy chọn giới hạn độ phân giải hoặc mã luồng `-F`, phụ đề `.srt`, lọc quảng cáo SponsorBlock), trích xuất nhạc MP3 kèm ảnh bìa/metadata, lấy cookie từ trình duyệt hoặc tệp `cookies.txt`, và tải hàng loạt từ `links.txt`.
* **Xem trước & hàng chờ tải (Download Queue):** Quét trước danh sách nội dung trong liên kết để chọn lọc mục cần tải, đưa vào bảng hàng chờ theo dõi trực tiếp **STT**, **Tiêu đề**, **Loại nội dung**, **Trạng thái** và **Tiến trình**.
* **Vị trí lưu tùy chỉnh & tự ghi nhớ cấu hình:** Mặc định lưu trực tiếp vào thư mục `Downloads` của tài khoản Windows hiện tại (không chia thư mục con theo nền tảng) và lưu lại đường dẫn, chế độ **Dark / Light Mode** cùng **ngôn ngữ** vào `config.json`.
* **Tự động kiểm tra/cập nhật thành phần & log có thể ẩn/hiện:** Tự tải và cập nhật các thành phần phụ trợ (`yt-dlp.exe`, `ffmpeg.exe`, `ffprobe.exe`, `deno.exe`) khi cần, đồng thời mặc định ẩn khung nhật ký lúc mở app và tự mở khi bắt đầu tải.
