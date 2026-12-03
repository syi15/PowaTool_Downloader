# PowaTool Downloader

**PowaTool Downloader** là ứng dụng Windows (WPF / .NET 8) hỗ trợ tải video, trích xuất nhạc MP3 chất lượng cao và tải hàng loạt danh sách phát từ YouTube cùng hàng chục nền tảng mạng xã hội phổ biến (TikTok, Facebook, Instagram, X/Twitter, Bilibili, SoundCloud, Threads, Douyin...).

Phần mềm đóng gói sẵn trọn bộ công cụ lõi (**yt-dlp**, **FFmpeg**, **FFprobe**, **Deno**), giúp người dùng cài đặt và sử dụng ngay mà không cần thao tác dòng lệnh phức tạp.

---

## Tính năng nổi bật

### 1. 8 chế độ tải xuống chuyên biệt
Phần mềm cung cấp 8 chế độ tối ưu sẵn cho từng nhu cầu thực tế:

| STT | Chế độ tải xuống | Mô tả chức năng |
| :-: | :--- | :--- |
| **1** | **YouTube - Tải Video (MP4)** | Tải video đơn lẻ từ YouTube, tự động ghép luồng hình ảnh và âm thanh chất lượng cao nhất sang định dạng `.mp4`. |
| **2** | **YouTube - Tải Nhạc MP3 chất lượng cao** | Trích xuất âm thanh ở mức chất lượng cao nhất (`320kbps / V0`), tự động nhúng ảnh bìa (thumbnail) và thông tin bài hát (metadata) vào tệp `.mp3`. |
| **3** | **YouTube - Tải trọn bộ danh sách phát Video** | Tự động phân tách toàn bộ playlist YouTube thành từng mục riêng lẻ trong hàng chờ để tải lần lượt ở định dạng `.mp4`. |
| **4** | **YouTube - Tải trọn bộ danh sách phát Nhạc MP3** | Tự động phân tách toàn bộ playlist nhạc YouTube và chuyển đổi hàng loạt sang tệp `.mp3` kèm ảnh bìa. |
| **5** | **Đa nền tảng - Tải Video công khai** | Hỗ trợ tải video công khai từ TikTok (không logo/watermark tùy nguồn), Facebook, X (Twitter), Instagram, Bilibili, Douyin, Threads, Vimeo, Twitch, Reddit, Pinterest... |
| **6** | **Đa nền tảng - Tải Nhạc MP3** | Trích xuất nhạc `.mp3` kèm ảnh bìa từ SoundCloud, TikTok, Facebook, Bilibili và nhiều trang chia sẻ âm thanh khác. |
| **7** | **Đa nền tảng - Tải Video cần Cookie trình duyệt** | Tải các video yêu cầu đăng nhập, giới hạn độ tuổi hoặc nhóm riêng tư trên Facebook, Instagram, Bilibili... bằng cách lấy Cookie trực tiếp từ trình duyệt (**Chrome**, **Edge**, **Brave**, **Firefox**) hoặc tệp `cookies.txt`. |
| **8** | **Tải hàng loạt nhiều liên kết từ `links.txt`** | Đọc danh sách nhiều đường dẫn (mỗi liên kết 1 dòng) từ tệp `links.txt` và tải toàn bộ theo định dạng **Video (MP4)** hoặc **Nhạc MP3**. |

---

### 2. Xem trước nội dung trước khi tải (Preview)
* Bấm nút **Xem trước** bên cạnh ô nhập liên kết (hoặc trong chế độ tải hàng loạt `links.txt`) để kiểm tra toàn bộ danh sách video/bài hát có trong liên kết trước khi tải.
* Hiển thị rõ **STT**, **Tiêu đề nội dung** và **Thời lượng**.
* Cho phép tích chọn từng mục lẻ hoặc bấm **Chọn tất cả**, sau đó chọn **Thêm mục đã chọn vào hàng chờ** hoặc **Thêm & Tải ngay**.
* Tự động bỏ qua các video đã bị xóa hoặc đặt ở chế độ riêng tư (`[Deleted video]`, `[Private video]`).

---

### 3. Bảng hàng chờ thông minh & Tự động nhận diện nền tảng
* **Tự động nhận diện nguồn tải:** Cột **Nền tảng** tự động phân loại nguồn của từng liên kết ngay khi thêm vào hàng chờ (*YouTube, YouTube Music, TikTok, Facebook, Instagram, X (Twitter), Bilibili, SoundCloud, Threads, Douyin, Xiaohongshu, Vimeo, Twitch...*).
* **Tự động tách Playlist:** Khi dán liên kết danh sách phát, phần mềm tự động bung từng bài/video thành các dòng độc lập trong hàng chờ để theo dõi tiến độ chi tiết từng tệp.
* **Theo dõi trực quan:** Hiển thị **Tiêu đề tệp thực tế**, **Nền tảng**, **Loại nội dung** (`Video (MP4)` / `Nhạc (MP3)`), **Trạng thái chi tiết** (tốc độ tải, thời gian còn lại ETA, giai đoạn ghép luồng FFmpeg) và **Thanh tiến trình (%)**.
* **Thao tác quản lý linh hoạt:**
  * **Tải hàng chờ:** Bắt đầu tải lần lượt các mục đang ở trạng thái *Đang chờ*.
  * **Xóa mục đã chọn:** Xóa một hoặc nhiều mục rời rạc (giữ phím `Ctrl` + nhấp chuột để chọn nhiều dòng, hoặc nhấn phím `Delete`).
  * **Xóa mục đã xong:** Dọn nhanh các mục đã *Hoàn tất*, *Đã hủy* hoặc *Lỗi*.
  * **Xóa tất cả / Hủy tải:** Dừng ngay tiến trình đang tải hoặc làm trống toàn bộ hàng chờ.

---

### 4. Tùy chỉnh độ phân giải & Tiện ích xử lý Video
* **Chọn độ phân giải linh hoạt:** *Cao nhất có sẵn*, *Tối đa 1080p (Full HD)*, *Tối đa 720p (HD)*, *Tối đa 480p (SD)*.
* **Tùy chọn mã luồng nâng cao (`-F`):** Cho phép bấm **Quét mã luồng (`-F`)** để xem danh sách toàn bộ định dạng video/audio gốc từ máy chủ và nhập mã luồng mong muốn (ví dụ: `137+140`).
* **Tải phụ đề Việt/Anh (`.srt`):** Tự động tải phụ đề gốc hoặc phụ đề dịch tự động tiếng Việt / tiếng Anh và chuyển đổi sang định dạng `.srt` phổ biến.
* **Lọc quảng cáo SponsorBlock:** Tự động cắt bỏ các đoạn quảng cáo tài trợ, phần giới thiệu (intro/outro) và kêu gọi đăng ký kênh bên trong video YouTube.

---

### 5. Giao diện cá nhân hóa & Cập nhật công cụ 1 chạm
* **Song ngữ Tiếng Việt / English:** Chuyển đổi tức thì toàn bộ giao diện sang Tiếng Việt hoặc Tiếng Anh bằng nút **Ngôn ngữ** trên thanh công cụ.
* **Chế độ Sáng / Tối (Dark / Light Mode):** Tùy chỉnh màu sắc giao diện phù hợp môi trường làm việc ngày hoặc đêm; tự động ghi nhớ thiết lập trong tệp `config.json`.
* **Quản lý thư mục lưu trữ:** Mặc định lưu vào thư mục `Downloads` của Windows, hỗ trợ đổi sang thư mục bất kỳ (**Chọn thư mục...**) và mở nhanh thư mục chứa tệp đã tải (**Mở thư mục**).
* **Nhật ký tiến trình (Process Log):** Khung hiển thị chi tiết tiến trình chạy ngầm của `yt-dlp` và `FFmpeg` (tự động mở khi đang tải và tự thu gọn sau khi hoàn tất, hoặc bật/tắt thủ công qua nút **Hiện nhật ký**).
* **Cập nhật công cụ tự động:** Bấm nút **Cập nhật công cụ** để nâng cấp `yt-dlp.exe`, `ffmpeg.exe` và `deno.exe` lên phiên bản mới nhất mỗi khi YouTube hoặc các nền tảng mạng xã hội thay đổi thuật toán.

---

## Yêu cầu hệ thống & Cài đặt

* **Hệ điều hành:** Windows 10 hoặc Windows 11 (64-bit).
* **Cài đặt nhanh:**
  1. Tải tệp cài đặt **`PowaTool_Downloader_Setup.exe`** tại mục [**Releases**](../../releases).
  2. Chạy tệp cài đặt, chọn ngôn ngữ (**Tiếng Việt** hoặc **English**) và tiến hành cài đặt (mặc định tại `C:\PowerTLU\Downloader`).
  3. Mở **PowaTool Downloader** từ biểu tượng ngoài màn hình Desktop hoặc Start Menu và bắt đầu sử dụng.

---

## Hướng dẫn sử dụng nhanh

1. **Chọn chế độ tải** tại mục **1. Chế độ tải xuống** (ví dụ: *YouTube - Tải Video (MP4)* hoặc *Đa nền tảng - Tải Video công khai*).
2. **Dán đường dẫn (URL)** vào mục **2. Đường dẫn liên kết** (có thể bấm **Xem trước** nếu là danh sách phát và muốn lọc bớt nội dung).
3. Kiểm tra **Vị trí lưu file** ở mục **3** và chọn **Độ phân giải / Phụ đề / SponsorBlock** ở mục **4** (nếu tải Video).
4. Bấm **THÊM VÀO HÀNG CHỜ & TẢI NGAY** (hoặc **Chỉ thêm vào hàng chờ** nếu muốn gom nhiều liên kết rồi tải cùng lúc).

---

## Công nghệ sử dụng

* **Giao diện & Lõi ứng dụng:** C# / WPF (.NET 8.0 Windows)
* **Công cụ tải & bóc tách luồng:** [yt-dlp](https://github.com/yt-dlp/yt-dlp)
* **Xử lý, ghép luồng & chuyển đổi đa phương tiện:** [FFmpeg](https://ffmpeg.org/)
* **Môi trường thực thi JavaScript giải mã chữ ký:** [Deno](https://deno.com/)
