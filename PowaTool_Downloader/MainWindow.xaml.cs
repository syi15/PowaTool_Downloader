using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PowaTool_Downloader
{
    public partial class MainWindow : Window
    {
        private enum UiState
        {
            Initializing,
            Idle,
            Downloading,
            Completed,
            Cancelled,
            Error
        }

        private readonly string _baseDir;
        private readonly string _downloadsDir;
        private readonly string _ytdlpPath;
        private readonly string _ffmpegPath;
        private readonly string _ffprobePath;
        private readonly string _denoPath;
        private readonly string _langConfigPath;

        private Process? _currentProcess;
        private bool _isCancelled;
        private bool _hasErrors;
        private string _lastError = string.Empty;

        // Mặc định Tiếng Việt (false), mặc định ẩn cửa sổ Log (false)
        private bool _isEnglish;
        private bool _depsReady;
        private bool _isLogVisible;
        private UiState _uiState = UiState.Initializing;

        private static readonly HttpClient Http = CreateHttpClient();

        public MainWindow()
        {
            InitializeComponent();

            _baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _downloadsDir = Path.Combine(_baseDir, "Downloads");
            _ytdlpPath = Path.Combine(_baseDir, "yt-dlp.exe");
            _ffmpegPath = Path.Combine(_baseDir, "ffmpeg.exe");
            _ffprobePath = Path.Combine(_baseDir, "ffprobe.exe");
            _denoPath = Path.Combine(_baseDir, "deno.exe");
            _langConfigPath = Path.Combine(_baseDir, "lang.cfg");

            Directory.CreateDirectory(_downloadsDir);

            if (File.Exists(_langConfigPath))
            {
                string saved = File.ReadAllText(_langConfigPath).Trim();
                _isEnglish = string.Equals(saved, "EN", StringComparison.OrdinalIgnoreCase);
            }

            SetLogVisibility(false);
            ApplyLanguage();
            Loaded += MainWindow_Loaded;
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PowaTool_Downloader/1.0");
            return client;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await EnsureDependenciesAsync(forceUpdate: false);
        }

        private void Window_Closing(object? sender, CancelEventArgs e)
        {
            if (_currentProcess != null && !_currentProcess.HasExited)
            {
                try
                {
                    _currentProcess.Kill(entireProcessTree: true);
                }
                catch { }
            }
        }

        // ====================================================================
        // ẨN / HIỆN KHUNG NHẬT KÝ TIẾN TRÌNH (LOGS)
        // ====================================================================
        private void BtnToggleLog_Click(object sender, RoutedEventArgs e)
        {
            SetLogVisibility(!_isLogVisible);
        }

        private void SetLogVisibility(bool visible)
        {
            _isLogVisible = visible;
            if (visible)
            {
                BorderLog.Visibility = Visibility.Visible;
                RowLog.Height = new GridLength(1, GridUnitType.Star);
                if (WindowState == WindowState.Normal)
                {
                    SizeToContent = SizeToContent.Manual;
                    MinHeight = 660;
                    if (Height < 660 || double.IsNaN(Height))
                        Height = 745;
                }
                TxtLog.ScrollToEnd();
            }
            else
            {
                BorderLog.Visibility = Visibility.Collapsed;
                RowLog.Height = GridLength.Auto;
                if (WindowState == WindowState.Normal)
                {
                    MinHeight = 0;
                    SizeToContent = SizeToContent.Height;
                }
            }

            UpdateToggleLogButtonText();
        }

        private void UpdateToggleLogButtonText()
        {
            if (_isEnglish)
            {
                BtnToggleLog.Content = _isLogVisible ? "Hide Log" : "Show Log";
                BtnToggleLog.ToolTip = _isLogVisible ? "Collapse process log panel" : "Expand process log panel";
            }
            else
            {
                BtnToggleLog.Content = _isLogVisible ? "Ẩn nhật ký" : "Hiện nhật ký";
                BtnToggleLog.ToolTip = _isLogVisible ? "Thu gọn khung nhật ký tiến trình" : "Mở rộng khung nhật ký tiến trình";
            }
        }

        // ====================================================================
        // CHUYỂN ĐỔI NGÔN NGỮ: FULL TIẾNG VIỆT <-> FULL TIẾNG ANH
        // ====================================================================
        private void BtnLang_Click(object sender, RoutedEventArgs e)
        {
            _isEnglish = !_isEnglish;
            try
            {
                File.WriteAllText(_langConfigPath, _isEnglish ? "EN" : "VI", Encoding.UTF8);
            }
            catch { }

            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            UpdateToggleLogButtonText();

            if (_isEnglish)
            {
                Title = "PowaTool - Multi-Platform Media Downloader";
                TxtHeaderSub.Text = "MULTI-PLATFORM MEDIA DOWNLOADER";
                BtnLang.Content = "Language: English";
                BtnLang.ToolTip = "Switch to Vietnamese (Tiếng Việt)";
                BtnUpdateTools.Content = "Update Tools";
                BtnOpenDownloads.Content = "Open Downloads";

                if (_uiState != UiState.Initializing)
                {
                    TxtDepStatus.Text = _depsReady
                        ? "Ready: All tool components are installed"
                        : "Warning: Missing tool components. Check internet and click 'Update Tools'.";
                }
                else
                {
                    TxtDepStatus.Text = "Checking tool components...";
                }

                TxtLblMode.Text = "1. Download Mode:";
                MItem0.Content = "1. YouTube - Download Video (MP4)";
                MItem1.Content = "2. YouTube - Download Best Quality MP3 Audio (with Cover)";
                MItem2.Content = "3. YouTube - Download Full Video Playlist (MP4)";
                MItem3.Content = "4. YouTube - Download Full MP3 Audio Playlist";
                MItem4.Content = "5. Multi-Platform - Download Public Video (TikTok, FB, X, IG, Bilibili...)";
                MItem5.Content = "6. Multi-Platform - Download MP3 Audio (SoundCloud, TikTok, FB, Bilibili...)";
                MItem6.Content = "7. Multi-Platform - Download Video with Browser Cookies (FB, IG, Bilibili...)";
                MItem7.Content = "8. Batch Download Multiple Links from links.txt";

                TxtLblUrl.Text = "2. Target Link (URL):";
                TxtUrl.ToolTip = "Paste video, audio, or playlist URL here";
                BtnPaste.Content = "Paste Link";

                TxtLblBatchFmt.Text = "Batch output format:";
                RadBatchVideo.Content = "Video (MP4)";
                RadBatchAudio.Content = "MP3 Audio (with Cover)";
                BtnEditLinks.Content = "Open / Edit links.txt";

                TxtLblBrowser.Text = "Browser with logged-in cookies:";
                BItem4.Content = "Use cookies.txt file (in the same folder as app)";

                TxtLblQuality.Text = "3. Video Resolution & Extras:";
                QItem0.Content = "Best Available";
                QItem1.Content = "Max 1080p (Full HD)";
                QItem2.Content = "Max 720p (HD)";
                QItem3.Content = "Max 480p (SD)";
                QItem4.Content = "Custom Stream ID (-F)";
                ChkSubs.Content = "Download VI/EN Subtitles (.srt)";
                ChkSponsorBlock.Content = "SponsorBlock Ad Removal";
                TxtCustomFmt.ToolTip = "Enter format code, e.g. 137+140 or 22";
                BtnScanFormats.Content = "Scan Formats (-F)";

                BtnStart.Content = "START DOWNLOAD";
                BtnCancel.Content = "Cancel";

                TxtLogHeader.Text = "Process Log:";
                BtnClearLog.Content = "Clear Log";

                ApplyStateLabelsEn();
            }
            else
            {
                Title = "PowaTool - Công cụ tải media đa nền tảng";
                TxtHeaderSub.Text = "CÔNG CỤ TẢI MEDIA ĐA NỀN TẢNG";
                BtnLang.Content = "Ngôn ngữ: Tiếng Việt";
                BtnLang.ToolTip = "Chuyển sang tiếng Anh (English)";
                BtnUpdateTools.Content = "Cập nhật công cụ";
                BtnOpenDownloads.Content = "Mở thư mục Downloads";

                if (_uiState != UiState.Initializing)
                {
                    TxtDepStatus.Text = _depsReady
                        ? "Sẵn sàng: Đã cài đặt đầy đủ thành phần của tool"
                        : "Cảnh báo: Thiếu thành phần của tool. Hãy kiểm tra mạng và bấm 'Cập nhật công cụ'.";
                }
                else
                {
                    TxtDepStatus.Text = "Đang kiểm tra các thành phần của tool...";
                }

                TxtLblMode.Text = "1. Chế độ tải xuống:";
                MItem0.Content = "1. YouTube - Tải Video (MP4)";
                MItem1.Content = "2. YouTube - Tải Nhạc MP3 chất lượng cao (kèm ảnh bìa)";
                MItem2.Content = "3. YouTube - Tải trọn bộ danh sách phát Video (MP4)";
                MItem3.Content = "4. YouTube - Tải trọn bộ danh sách phát Nhạc MP3";
                MItem4.Content = "5. Đa nền tảng - Tải Video công khai (TikTok, FB, X, IG, Bilibili...)";
                MItem5.Content = "6. Đa nền tảng - Tải Nhạc MP3 (SoundCloud, TikTok, FB, Bilibili...)";
                MItem6.Content = "7. Đa nền tảng - Tải Video cần Cookie trình duyệt (FB, IG, Bilibili...)";
                MItem7.Content = "8. Tải hàng loạt nhiều liên kết từ tệp links.txt";

                TxtLblUrl.Text = "2. Đường dẫn liên kết (URL):";
                TxtUrl.ToolTip = "Dán liên kết video, nhạc hoặc danh sách phát vào đây";
                BtnPaste.Content = "Dán liên kết";

                TxtLblBatchFmt.Text = "Định dạng tải hàng loạt:";
                RadBatchVideo.Content = "Video (MP4)";
                RadBatchAudio.Content = "Nhạc MP3 (kèm ảnh bìa)";
                BtnEditLinks.Content = "Mở / Sửa links.txt";

                TxtLblBrowser.Text = "Trình duyệt lấy Cookie đăng nhập:";
                BItem4.Content = "Dùng tệp cookies.txt (đặt cùng thư mục phần mềm)";

                TxtLblQuality.Text = "3. Độ phân giải & Tiện ích Video:";
                QItem0.Content = "Cao nhất có sẵn";
                QItem1.Content = "Tối đa 1080p (Full HD)";
                QItem2.Content = "Tối đa 720p (HD)";
                QItem3.Content = "Tối đa 480p (SD)";
                QItem4.Content = "Tùy chọn mã luồng (-F)";
                ChkSubs.Content = "Tải phụ đề Việt/Anh (.srt)";
                ChkSponsorBlock.Content = "Lọc quảng cáo SponsorBlock";
                TxtCustomFmt.ToolTip = "Nhập mã định dạng, ví dụ: 137+140 hoặc 22";
                BtnScanFormats.Content = "Quét mã luồng (-F)";

                BtnStart.Content = "BẮT ĐẦU TẢI XUỐNG";
                BtnCancel.Content = "Hủy tải";

                TxtLogHeader.Text = "Nhật ký tiến trình:";
                BtnClearLog.Content = "Xóa nhật ký";

                ApplyStateLabelsVi();
            }
        }

        private void ApplyStateLabelsVi()
        {
            switch (_uiState)
            {
                case UiState.Initializing:
                    TxtCurrentTitle.Text = "Đang kiểm tra hệ thống...";
                    TxtStatus.Text = "Trạng thái: Đang kiểm tra các thành phần của tool";
                    TxtSpeed.Text = "Tốc độ: --";
                    TxtEta.Text = "Còn lại: --";
                    break;
                case UiState.Idle:
                    TxtCurrentTitle.Text = "Sẵn sàng nhận liên kết...";
                    TxtStatus.Text = "Trạng thái: Đang chờ thao tác";
                    TxtSpeed.Text = "Tốc độ: --";
                    TxtEta.Text = "Còn lại: --";
                    break;
                case UiState.Completed:
                    TxtPercent.Text = "100% - Hoàn tất";
                    TxtStatus.Text = "Tải xuống thành công! Tệp đã lưu trong thư mục Downloads.";
                    TxtSpeed.Text = "Tốc độ: Xong";
                    TxtEta.Text = "Còn lại: 00:00";
                    break;
                case UiState.Cancelled:
                    TxtPercent.Text = "Đã hủy";
                    TxtStatus.Text = "Người dùng đã hủy tiến trình tải.";
                    break;
                case UiState.Error:
                    TxtPercent.Text = "Có lỗi xảy ra";
                    TxtStatus.Text = string.IsNullOrEmpty(_lastError)
                        ? "Có lỗi trong quá trình tải (xem chi tiết ở khung Nhật ký)."
                        : "Lỗi: " + _lastError;
                    break;
            }
        }

        private void ApplyStateLabelsEn()
        {
            switch (_uiState)
            {
                case UiState.Initializing:
                    TxtCurrentTitle.Text = "Checking system components...";
                    TxtStatus.Text = "Status: Checking tool components";
                    TxtSpeed.Text = "Speed: --";
                    TxtEta.Text = "ETA: --";
                    break;
                case UiState.Idle:
                    TxtCurrentTitle.Text = "Ready to receive link...";
                    TxtStatus.Text = "Status: Waiting for action";
                    TxtSpeed.Text = "Speed: --";
                    TxtEta.Text = "ETA: --";
                    break;
                case UiState.Completed:
                    TxtPercent.Text = "100% - Completed";
                    TxtStatus.Text = "Completed! Files are saved in the Downloads folder.";
                    TxtSpeed.Text = "Speed: Done";
                    TxtEta.Text = "ETA: 00:00";
                    break;
                case UiState.Cancelled:
                    TxtPercent.Text = "Cancelled";
                    TxtStatus.Text = "Download cancelled by user.";
                    break;
                case UiState.Error:
                    TxtPercent.Text = "Error occurred";
                    TxtStatus.Text = string.IsNullOrEmpty(_lastError)
                        ? "An error occurred (check Process Log below)."
                        : "Error: " + _lastError;
                    break;
            }
        }

        // ====================================================================
        // KIỂM TRA, TẢI VÀ CẬP NHẬT THÀNH PHẦN CỦA TOOL
        // ====================================================================
        private async Task EnsureDependenciesAsync(bool forceUpdate)
        {
            _uiState = UiState.Initializing;
            SetControlsEnabled(false);

            try
            {
                bool needYtdlp = !File.Exists(_ytdlpPath);
                bool needFfmpeg = forceUpdate || !File.Exists(_ffmpegPath) || !File.Exists(_ffprobePath);
                bool needDeno = forceUpdate || !File.Exists(_denoPath);

                if (needYtdlp || needFfmpeg || needDeno || forceUpdate)
                {
                    ProgBar.IsIndeterminate = true;
                    TxtPercent.Text = _isEnglish ? "Downloading components..." : "Đang tải thành phần...";
                    TxtCurrentTitle.Text = _isEnglish ? "Setting up tool components..." : "Đang thiết lập các thành phần của tool...";
                    TxtStatus.Text = _isEnglish
                        ? "Status: Downloading missing components..."
                        : "Trạng thái: Đang tải các thành phần còn thiếu...";
                }

                if (needYtdlp)
                {
                    TxtDepStatus.Text = _isEnglish
                        ? "[1/3] Downloading latest yt-dlp.exe..."
                        : "[1/3] Đang tải yt-dlp.exe bản mới nhất...";
                    AppendLog(TxtDepStatus.Text);
                    await DownloadFileAsync("https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe", _ytdlpPath);
                }
                else if (forceUpdate)
                {
                    TxtDepStatus.Text = _isEnglish
                        ? "[1/3] Checking and updating yt-dlp.exe..."
                        : "[1/3] Đang kiểm tra và cập nhật yt-dlp.exe...";
                    AppendLog(TxtDepStatus.Text);
                    await RunSimpleProcessAsync(_ytdlpPath, new[] { "-U" });
                }

                if (needFfmpeg)
                {
                    TxtDepStatus.Text = _isEnglish
                        ? "[2/3] Downloading and extracting ffmpeg.exe + ffprobe.exe..."
                        : "[2/3] Đang tải và giải nén ffmpeg.exe + ffprobe.exe...";
                    AppendLog(TxtDepStatus.Text);
                    await DownloadAndExtractZipAsync(
                        "https://github.com/yt-dlp/FFmpeg-Builds/releases/latest/download/ffmpeg-master-latest-win64-gpl.zip",
                        "_tmp_ffmpeg",
                        new[] { "ffmpeg.exe", "ffprobe.exe" });
                }

                if (needDeno)
                {
                    TxtDepStatus.Text = _isEnglish
                        ? "[3/3] Downloading and extracting deno.exe..."
                        : "[3/3] Đang tải và giải nén deno.exe...";
                    AppendLog(TxtDepStatus.Text);
                    await DownloadAndExtractZipAsync(
                        "https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip",
                        "_tmp_deno",
                        new[] { "deno.exe" });
                }

                _depsReady = File.Exists(_ytdlpPath) && File.Exists(_ffmpegPath) &&
                             File.Exists(_ffprobePath) && File.Exists(_denoPath);

                if (_depsReady)
                {
                    TxtDepStatus.Text = _isEnglish
                        ? "Ready: All tool components are installed"
                        : "Sẵn sàng: Đã cài đặt đầy đủ thành phần của tool";
                    TxtDepStatus.Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153));
                    if (needYtdlp || needFfmpeg || needDeno || forceUpdate)
                    {
                        AppendLog(_isEnglish
                            ? "[READY] All tool components are installed!"
                            : "[SẴN SÀNG] Đã cài đặt đầy đủ thành phần của tool!");
                    }
                }
                else
                {
                    TxtDepStatus.Text = _isEnglish
                        ? "Warning: Missing tool components. Check internet and click 'Update Tools'."
                        : "Cảnh báo: Thiếu thành phần của tool. Hãy kiểm tra mạng và bấm 'Cập nhật công cụ'.";
                    TxtDepStatus.Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36));
                }

                _uiState = UiState.Idle;
                ApplyLanguage();
            }
            catch (Exception ex)
            {
                _uiState = UiState.Error;
                _lastError = ex.Message;
                TxtDepStatus.Text = (_isEnglish ? "Error downloading tool components: " : "Lỗi tải thành phần của tool: ") + ex.Message;
                TxtDepStatus.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
                AppendLog((_isEnglish ? "[ERROR] " : "[LỖI] ") + ex.Message);
                ApplyLanguage();
            }
            finally
            {
                ProgBar.IsIndeterminate = false;
                ProgBar.Value = 0;
                TxtPercent.Text = "0%";
                SetControlsEnabled(true);
            }
        }

        private async Task DownloadFileAsync(string url, string destinationPath)
        {
            using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            long? totalBytes = response.Content.Headers.ContentLength;
            await using var contentStream = await response.Content.ReadAsStreamAsync();
            await using var fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

            var buffer = new byte[81920];
            long totalRead = 0;
            int bytesRead;

            while ((bytesRead = await contentStream.ReadAsync(buffer)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead));
                totalRead += bytesRead;

                if (totalBytes.HasValue && totalBytes.Value > 0)
                {
                    double pct = (double)totalRead / totalBytes.Value * 100.0;
                    ProgBar.IsIndeterminate = false;
                    ProgBar.Value = pct;
                    TxtPercent.Text = $"{pct:0.0}% ({totalRead / 1048576.0:0.0} / {totalBytes.Value / 1048576.0:0.0} MB)";
                }
            }
        }

        private async Task DownloadAndExtractZipAsync(string zipUrl, string tempFolderName, string[] targetExeNames)
        {
            string tempDir = Path.Combine(_baseDir, tempFolderName);
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            Directory.CreateDirectory(tempDir);

            string zipPath = Path.Combine(tempDir, "package.zip");
            try
            {
                await DownloadFileAsync(zipUrl, zipPath);
                ProgBar.IsIndeterminate = true;
                TxtPercent.Text = _isEnglish ? "Extracting..." : "Đang giải nén...";

                await Task.Run(() =>
                {
                    string extractDir = Path.Combine(tempDir, "extracted");
                    ZipFile.ExtractToDirectory(zipPath, extractDir, true);

                    foreach (string exeName in targetExeNames)
                    {
                        string[] found = Directory.GetFiles(extractDir, exeName, SearchOption.AllDirectories);
                        if (found.Length > 0)
                        {
                            File.Copy(found[0], Path.Combine(_baseDir, exeName), overwrite: true);
                        }
                    }
                });
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    try { Directory.Delete(tempDir, true); } catch { }
                }
            }
        }

        // ====================================================================
        // SỰ KIỆN GIAO DIỆN
        // ====================================================================
        private void CmbMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdateDynamicPanels();
        }

        private void BatchType_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdateDynamicPanels();
        }

        private void CmbQuality_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            PanelCustomFmt.Visibility = CmbQuality.SelectedIndex == 4 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateDynamicPanels()
        {
            int mode = CmbMode.SelectedIndex;
            bool isBatch = mode == 7;
            bool isCookieMode = mode == 6;

            PanelUrl.Visibility = isBatch ? Visibility.Collapsed : Visibility.Visible;
            PanelBatch.Visibility = isBatch ? Visibility.Visible : Visibility.Collapsed;
            PanelBrowser.Visibility = isCookieMode ? Visibility.Visible : Visibility.Collapsed;

            bool isAudioOnly = mode == 1 || mode == 3 || mode == 5 || (isBatch && RadBatchAudio.IsChecked == true);
            PanelVideoOptions.Visibility = isAudioOnly ? Visibility.Collapsed : Visibility.Visible;
        }

        private void BtnPaste_Click(object sender, RoutedEventArgs e)
        {
            if (Clipboard.ContainsText())
            {
                TxtUrl.Text = Clipboard.GetText().Trim();
            }
        }

        private void BtnOpenDownloads_Click(object sender, RoutedEventArgs e)
        {
            Directory.CreateDirectory(_downloadsDir);
            Process.Start(new ProcessStartInfo("explorer.exe", _downloadsDir) { UseShellExecute = true });
        }

        private void BtnEditLinks_Click(object sender, RoutedEventArgs e)
        {
            string linksFile = EnsureLinksFileExists();
            Process.Start(new ProcessStartInfo("notepad.exe", linksFile) { UseShellExecute = true });
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            TxtLog.Clear();
        }

        private async void BtnUpdateTools_Click(object sender, RoutedEventArgs e)
        {
            SetLogVisibility(true);
            await EnsureDependenciesAsync(forceUpdate: true);
        }

        private async void BtnScanFormats_Click(object sender, RoutedEventArgs e)
        {
            string url = TxtUrl.Text.Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(url))
            {
                MessageBox.Show(
                    _isEnglish ? "Please paste a video link before scanning formats!" : "Vui lòng dán đường dẫn video trước khi quét mã luồng!",
                    _isEnglish ? "Missing Link" : "Thiếu đường dẫn",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetLogVisibility(true);
            SetControlsEnabled(false);
            TxtStatus.Text = _isEnglish ? "Status: Scanning available formats (-F)..." : "Trạng thái: Đang quét danh sách định dạng (-F)...";
            ProgBar.IsIndeterminate = true;
            AppendLog($"\n--- {(_isEnglish ? "Scanning formats for" : "Quét định dạng cho")}: {url} ---");

            try
            {
                var args = new List<string> { "--no-playlist", "--encoding", "utf-8", "-F" };
                if (CmbMode.SelectedIndex == 6) AddCookieArgs(args);
                args.Add(url);

                await RunSimpleProcessAsync(_ytdlpPath, args);
                TxtStatus.Text = _isEnglish
                    ? "Status: Scan complete! Check format codes in the Process Log below."
                    : "Trạng thái: Quét xong! Xem mã định dạng ở khung Nhật ký bên dưới.";
            }
            finally
            {
                ProgBar.IsIndeterminate = false;
                SetControlsEnabled(true);
            }
        }

        // ====================================================================
        // THỰC THI TẢI XUỐNG CHÍNH
        // ====================================================================
        private async void BtnStart_Click(object sender, RoutedEventArgs e)
        {
            if (!File.Exists(_ytdlpPath))
            {
                await EnsureDependenciesAsync(forceUpdate: false);
                if (!File.Exists(_ytdlpPath)) return;
            }

            int mode = CmbMode.SelectedIndex;
            string url = TxtUrl.Text.Trim().Trim('"');
            string linksFile = Path.Combine(_baseDir, "links.txt");

            if (mode != 7 && string.IsNullOrWhiteSpace(url))
            {
                MessageBox.Show(
                    _isEnglish ? "Please enter a link to download!" : "Bạn chưa nhập đường dẫn cần tải!",
                    _isEnglish ? "Notice" : "Thông báo",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                TxtUrl.Focus();
                return;
            }

            if (mode == 7)
            {
                linksFile = EnsureLinksFileExists();
                bool hasValidLink = false;
                foreach (string line in File.ReadAllLines(linksFile))
                {
                    string trimmed = line.Trim();
                    if (!string.IsNullOrEmpty(trimmed) && !trimmed.StartsWith("#"))
                    {
                        hasValidLink = true;
                        break;
                    }
                }

                if (!hasValidLink)
                {
                    MessageBox.Show(
                        _isEnglish ? "No valid links found in links.txt. Paste links and save the file!" : "Tệp links.txt chưa có đường dẫn hợp lệ nào. Hãy dán liên kết vào và lưu lại!",
                        _isEnglish ? "links.txt is empty" : "Tệp links.txt trống",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    Process.Start(new ProcessStartInfo("notepad.exe", linksFile) { UseShellExecute = true });
                    return;
                }
            }

            // Tự động mở khung Nhật ký khi bắt đầu tải
            SetLogVisibility(true);

            List<string> args = BuildYtDlpArguments(mode, url, linksFile);

            _isCancelled = false;
            _hasErrors = false;
            _lastError = string.Empty;
            _uiState = UiState.Downloading;

            SetControlsEnabled(false);
            BtnCancel.IsEnabled = true;

            ProgBar.Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248));
            ProgBar.IsIndeterminate = true;
            ProgBar.Value = 0;
            TxtPercent.Text = _isEnglish ? "Connecting..." : "Đang kết nối...";
            TxtCurrentTitle.Text = _isEnglish ? "Fetching information from server..." : "Đang lấy thông tin từ máy chủ...";
            TxtItemBadge.Text = string.Empty;
            TxtStatus.Text = _isEnglish ? "Status: Starting yt-dlp..." : "Trạng thái: Đang khởi chạy yt-dlp...";
            TxtSpeed.Text = _isEnglish ? "Speed: --" : "Tốc độ: --";
            TxtEta.Text = _isEnglish ? "ETA: --" : "Còn lại: --";
            AppendLog("\n====================================================");
            AppendLog($"{(_isEnglish ? "Starting task" : "Bắt đầu tác vụ")}: {((ComboBoxItem)CmbMode.SelectedItem).Content}");

            try
            {
                int exitCode = await RunYtDlpDownloadAsync(args);

                ProgBar.IsIndeterminate = false;
                if (_isCancelled)
                {
                    _uiState = UiState.Cancelled;
                    ProgBar.Foreground = new SolidColorBrush(Color.FromRgb(245, 158, 11));
                    AppendLog(_isEnglish ? "[CANCELLED] Download stopped." : "[ĐÃ HỦY] Tiến trình tải đã dừng.");
                }
                else if (exitCode == 0 && !_hasErrors)
                {
                    _uiState = UiState.Completed;
                    ProgBar.Value = 100;
                    ProgBar.Foreground = new SolidColorBrush(Color.FromRgb(34, 197, 94));
                    AppendLog(_isEnglish ? "[COMPLETED] All tasks finished!" : "[HOÀN TẤT] Đã xử lý xong toàn bộ tác vụ!");
                }
                else
                {
                    _uiState = UiState.Error;
                    ProgBar.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                }

                ApplyLanguage();
            }
            finally
            {
                BtnCancel.IsEnabled = false;
                SetControlsEnabled(true);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (_currentProcess != null && !_currentProcess.HasExited)
            {
                _isCancelled = true;
                TxtStatus.Text = _isEnglish ? "Status: Stopping process..." : "Trạng thái: Đang dừng tiến trình...";
                try
                {
                    _currentProcess.Kill(entireProcessTree: true);
                }
                catch { }
            }
        }

        private List<string> BuildYtDlpArguments(int mode, string url, string linksFile)
        {
            var args = new List<string>
            {
                "--newline",
                "--progress",
                "--no-warnings",
                "--encoding",
                "utf-8"
            };

            string fmt = GetFormatString();
            bool useSubs = ChkSubs.IsChecked == true;
            bool useSb = ChkSponsorBlock.IsChecked == true;

            switch (mode)
            {
                case 0: // YouTube Video
                    AddVideoArgs(args, fmt, useSubs, useSb);
                    args.Add("--no-playlist");
                    args.Add("-o");
                    args.Add(@"Downloads\YouTube\%(title)s.%(ext)s");
                    args.Add(url);
                    break;

                case 1: // YouTube MP3
                    AddAudioArgs(args);
                    args.Add("--no-playlist");
                    args.Add("-o");
                    args.Add(@"Downloads\Audio_MP3\%(title)s.%(ext)s");
                    args.Add(url);
                    break;

                case 2: // YouTube Playlist Video
                    args.Add("--ignore-errors");
                    AddVideoArgs(args, fmt, useSubs, useSb);
                    args.Add("-o");
                    args.Add(@"Downloads\YouTube\%(playlist_title)s\%(playlist_index)02d - %(title)s.%(ext)s");
                    args.Add(url);
                    break;

                case 3: // YouTube Playlist MP3
                    args.Add("--ignore-errors");
                    AddAudioArgs(args);
                    args.Add("-o");
                    args.Add(@"Downloads\Audio_MP3\%(playlist_title)s\%(playlist_index)02d - %(title)s.%(ext)s");
                    args.Add(url);
                    break;

                case 4: // Multi-platform Public Video
                    AddVideoArgs(args, fmt, useSubs, useSb);
                    args.Add("--no-playlist");
                    args.Add("-o");
                    args.Add(@"Downloads\%(extractor_key)s\%(title).100s [%(id)s].%(ext)s");
                    args.Add(url);
                    break;

                case 5: // Multi-platform MP3 (SoundCloud, TikTok, FB...)
                    args.Add("--ignore-errors");
                    AddAudioArgs(args);
                    args.Add("--add-metadata");
                    args.Add("-o");
                    args.Add(@"Downloads\Audio_MP3\%(extractor_key)s\%(title).100s [%(id)s].%(ext)s");
                    args.Add(url);
                    break;

                case 6: // Cookie Video
                    AddCookieArgs(args);
                    AddVideoArgs(args, fmt, useSubs, useSb);
                    args.Add("--no-playlist");
                    args.Add("-o");
                    args.Add(@"Downloads\%(extractor_key)s\%(title).100s [%(id)s].%(ext)s");
                    args.Add(url);
                    break;

                case 7: // Batch links.txt
                    args.Add("--ignore-errors");
                    if (RadBatchAudio.IsChecked == true)
                    {
                        AddAudioArgs(args);
                        args.Add("-a");
                        args.Add(linksFile);
                        args.Add("-o");
                        args.Add(@"Downloads\Batch_MP3\%(title).100s [%(id)s].%(ext)s");
                    }
                    else
                    {
                        AddVideoArgs(args, fmt, useSubs, useSb);
                        args.Add("-a");
                        args.Add(linksFile);
                        args.Add("-o");
                        args.Add(@"Downloads\Batch_Video\%(extractor_key)s\%(title).100s [%(id)s].%(ext)s");
                    }
                    break;
            }

            return args;
        }

        private string GetFormatString()
        {
            return CmbQuality.SelectedIndex switch
            {
                1 => "bv*[height<=1080][ext=mp4]+ba[ext=m4a]/bv*[height<=1080]+ba/b[height<=1080]/b",
                2 => "bv*[height<=720][ext=mp4]+ba[ext=m4a]/bv*[height<=720]+ba/b[height<=720]/b",
                3 => "bv*[height<=480][ext=mp4]+ba[ext=m4a]/bv*[height<=480]+ba/b[height<=480]/b",
                4 when !string.IsNullOrWhiteSpace(TxtCustomFmt.Text) => TxtCustomFmt.Text.Trim(),
                _ => "bv*[ext=mp4]+ba[ext=m4a]/bv*+ba/b"
            };
        }

        private static void AddVideoArgs(List<string> args, string fmt, bool useSubs, bool useSb)
        {
            args.Add("-f");
            args.Add(fmt);

            if (useSubs)
            {
                args.Add("--write-subs");
                args.Add("--write-auto-subs");
                args.Add("--sub-langs");
                args.Add("vi.*,en.*");
                args.Add("--convert-subs");
                args.Add("srt");
            }

            if (useSb)
            {
                args.Add("--sponsorblock-remove");
                args.Add("sponsor,intro,outro,selfpromo,interaction");
            }

            args.Add("--merge-output-format");
            args.Add("mp4");
        }

        private static void AddAudioArgs(List<string> args)
        {
            args.Add("-x");
            args.Add("--audio-format");
            args.Add("mp3");
            args.Add("--audio-quality");
            args.Add("0");
            args.Add("--embed-thumbnail");
        }

        private void AddCookieArgs(List<string> args)
        {
            switch (CmbBrowser.SelectedIndex)
            {
                case 0:
                    args.Add("--cookies-from-browser");
                    args.Add("chrome");
                    break;
                case 1:
                    args.Add("--cookies-from-browser");
                    args.Add("edge");
                    break;
                case 2:
                    args.Add("--cookies-from-browser");
                    args.Add("brave");
                    break;
                case 3:
                    args.Add("--cookies-from-browser");
                    args.Add("firefox");
                    break;
                case 4:
                    args.Add("--cookies");
                    args.Add("cookies.txt");
                    break;
            }
        }

        // ====================================================================
        // CHẠY TIẾN TRÌNH & BÓC TÁCH TIẾN ĐỘ (ÉP LUỒNG DỮ LIỆU UTF-8)
        // ====================================================================
        private async Task<int> RunYtDlpDownloadAsync(List<string> arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = _ytdlpPath,
                WorkingDirectory = _baseDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            psi.Environment["PYTHONUTF8"] = "1";
            psi.Environment["PYTHONIOENCODING"] = "utf-8";

            foreach (string arg in arguments)
                psi.ArgumentList.Add(arg);

            _currentProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };

            _currentProcess.OutputDataReceived += (_, e) =>
            {
                if (e.Data != null)
                    Dispatcher.Invoke(() => ParseOutputLine(e.Data));
            };

            _currentProcess.ErrorDataReceived += (_, e) =>
            {
                if (e.Data != null)
                    Dispatcher.Invoke(() => ParseOutputLine(e.Data));
            };

            _currentProcess.Start();
            _currentProcess.BeginOutputReadLine();
            _currentProcess.BeginErrorReadLine();

            await _currentProcess.WaitForExitAsync();
            int code = _currentProcess.ExitCode;
            _currentProcess.Dispose();
            _currentProcess = null;
            return code;
        }

        private async Task RunSimpleProcessAsync(string exePath, IEnumerable<string> arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = _baseDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            psi.Environment["PYTHONUTF8"] = "1";
            psi.Environment["PYTHONIOENCODING"] = "utf-8";

            foreach (string arg in arguments)
                psi.ArgumentList.Add(arg);

            using var proc = new Process { StartInfo = psi };
            proc.OutputDataReceived += (_, e) => { if (e.Data != null) Dispatcher.Invoke(() => AppendLog(e.Data)); };
            proc.ErrorDataReceived += (_, e) => { if (e.Data != null) Dispatcher.Invoke(() => AppendLog(e.Data)); };

            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            await proc.WaitForExitAsync();
        }

        private void ParseOutputLine(string line)
        {
            AppendLog(line);

            var mPlaylist = Regex.Match(line, @"^\[download\] Downloading playlist:\s*(.+)$");
            if (mPlaylist.Success)
            {
                TxtCurrentTitle.Text = (_isEnglish ? "Playlist: " : "Danh sách phát: ") + mPlaylist.Groups[1].Value.Trim();
                return;
            }

            var mItem = Regex.Match(line, @"^\[download\] Downloading item (\d+) of (\d+)");
            if (mItem.Success)
            {
                TxtItemBadge.Text = _isEnglish
                    ? $"Item {mItem.Groups[1].Value} / {mItem.Groups[2].Value}"
                    : $"Mục {mItem.Groups[1].Value} / {mItem.Groups[2].Value}";
                ProgBar.IsIndeterminate = true;
                ProgBar.Value = 0;
                TxtPercent.Text = _isEnglish ? "Preparing..." : "Đang chuẩn bị...";
                return;
            }

            var mDest = Regex.Match(line, @"^\[download\] Destination:\s*(.+)$");
            if (mDest.Success)
            {
                string fileName = Path.GetFileNameWithoutExtension(mDest.Groups[1].Value.Trim());
                if (!string.IsNullOrWhiteSpace(fileName))
                    TxtCurrentTitle.Text = fileName;
                TxtStatus.Text = _isEnglish ? "Status: Downloading stream..." : "Trạng thái: Đang tải luồng dữ liệu...";
                return;
            }

            var mProg = Regex.Match(line, @"^\[download\]\s+(\d+(?:\.\d+)?)%\s+of\s+~?\s*([^\s]+)\s+at\s+([^\s]+)\s+ETA\s+([^\s]+)");
            if (mProg.Success)
            {
                double pct = double.Parse(mProg.Groups[1].Value, CultureInfo.InvariantCulture);
                ProgBar.IsIndeterminate = false;
                ProgBar.Value = pct;
                TxtPercent.Text = $"{pct:0.0}%";
                TxtStatus.Text = _isEnglish
                    ? $"Status: Downloading ({mProg.Groups[2].Value})..."
                    : $"Trạng thái: Đang tải ({mProg.Groups[2].Value})...";
                TxtSpeed.Text = (_isEnglish ? "Speed: " : "Tốc độ: ") + mProg.Groups[3].Value;
                TxtEta.Text = (_isEnglish ? "ETA: " : "Còn lại: ") + mProg.Groups[4].Value;
                return;
            }

            var mDone100 = Regex.Match(line, @"^\[download\]\s+100%\s+of\s+([^\s]+)");
            if (mDone100.Success)
            {
                ProgBar.IsIndeterminate = false;
                ProgBar.Value = 100;
                TxtPercent.Text = "100%";
                TxtStatus.Text = _isEnglish
                    ? $"Status: Downloaded ({mDone100.Groups[1].Value})..."
                    : $"Trạng thái: Đã tải xong ({mDone100.Groups[1].Value})...";
                return;
            }

            if (Regex.IsMatch(line, @"^\[(Merger|ExtractAudio|VideoConvertor|EmbedThumbnail|SubtitlesConvertor)\]"))
            {
                ProgBar.IsIndeterminate = true;
                TxtPercent.Text = _isEnglish ? "FFmpeg Processing..." : "Đang xử lý FFmpeg...";
                TxtStatus.Text = _isEnglish
                    ? "Status: Merging video / converting MP3 / embedding cover..."
                    : "Trạng thái: Đang ghép video / chuyển đổi MP3 / nhúng ảnh bìa...";
                return;
            }

            if (line.StartsWith("[SponsorBlock]"))
            {
                TxtStatus.Text = _isEnglish
                    ? "Status: Removing SponsorBlock segments..."
                    : "Trạng thái: Đang lọc đoạn quảng cáo SponsorBlock...";
                return;
            }

            if (line.StartsWith("ERROR:"))
            {
                _hasErrors = true;
                _lastError = line.Substring(6).Trim();
            }
        }

        private string EnsureLinksFileExists()
        {
            string linksFile = Path.Combine(_baseDir, "links.txt");
            if (!File.Exists(linksFile))
            {
                var lines = _isEnglish
                    ? new[]
                    {
                        "# Paste video or audio links into this file (one link per line)",
                        "# Lines starting with # will be ignored automatically.",
                        "# Example:",
                        "# https://www.youtube.com/watch?v=dQw4w9WgXcQ"
                    }
                    : new[]
                    {
                        "# Dán danh sách các liên kết video hoặc nhạc vào tệp này (mỗi liên kết 1 dòng)",
                        "# Các dòng bắt đầu bằng dấu # sẽ được bỏ qua tự động.",
                        "# Ví dụ:",
                        "# https://www.youtube.com/watch?v=dQw4w9WgXcQ"
                    };
                File.WriteAllLines(linksFile, lines, Encoding.UTF8);
            }
            return linksFile;
        }

        private void AppendLog(string text)
        {
            TxtLog.AppendText(text + Environment.NewLine);
            TxtLog.ScrollToEnd();
        }

        private void SetControlsEnabled(bool enabled)
        {
            CmbMode.IsEnabled = enabled;
            TxtUrl.IsEnabled = enabled;
            BtnPaste.IsEnabled = enabled;
            PanelBatch.IsEnabled = enabled;
            CmbBrowser.IsEnabled = enabled;
            PanelVideoOptions.IsEnabled = enabled;
            BtnStart.IsEnabled = enabled;
            BtnUpdateTools.IsEnabled = enabled;
            BtnLang.IsEnabled = enabled;
        }
    }
}