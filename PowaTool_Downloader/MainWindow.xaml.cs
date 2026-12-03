using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PowaTool_Downloader
{
    public enum QueueItemState
    {
        Queued,
        Downloading,
        Processing,
        Completed,
        Cancelled,
        Error
    }

    public class AppConfig
    {
        public bool IsEnglish { get; set; }
        public bool IsDarkTheme { get; set; } = true;
        public string SaveDirectory { get; set; } = string.Empty;
    }

    public class PreviewItem : INotifyPropertyChanged
    {
        private bool _isSelected = true;
        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        public int Index { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public string Duration { get; set; } = "--";
        public string ExtractorHint { get; set; } = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class DownloadQueueItem : INotifyPropertyChanged
    {
        public static bool IsEnglishGlobal { get; set; }

        private int _index;
        private string _title = string.Empty;
        private string _platformKey = string.Empty;
        private QueueItemState _state = QueueItemState.Queued;
        private string _detailInfo = string.Empty;
        private double _progress;
        private bool _isIndeterminate;

        public int Index
        {
            get => _index;
            set { _index = value; OnPropertyChanged(); }
        }

        public string Title
        {
            get => _title;
            set { _title = value; OnPropertyChanged(); }
        }

        public string PlatformKey
        {
            get => _platformKey;
            set
            {
                _platformKey = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PlatformDisplay));
            }
        }

        public string PlatformDisplay
        {
            get
            {
                if (string.IsNullOrWhiteSpace(PlatformKey) || PlatformKey == "OTHER")
                    return IsEnglishGlobal ? "Other" : "Khác";
                return PlatformKey;
            }
        }

        public string Url { get; set; } = string.Empty;
        public bool IsAudio { get; set; }
        public bool IsPlaylist { get; set; }
        public string FormatString { get; set; } = string.Empty;
        public bool UseSubs { get; set; }
        public bool UseSponsorBlock { get; set; }
        public int CookieBrowserIndex { get; set; } = -1;

        public QueueItemState State
        {
            get => _state;
            set
            {
                _state = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusDisplay));
                OnPropertyChanged(nameof(ProgressText));
                OnPropertyChanged(nameof(BarColor));
            }
        }

        public string DetailInfo
        {
            get => _detailInfo;
            set
            {
                _detailInfo = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusDisplay));
            }
        }

        public double Progress
        {
            get => _progress;
            set
            {
                _progress = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ProgressText));
            }
        }

        public bool IsIndeterminate
        {
            get => _isIndeterminate;
            set
            {
                _isIndeterminate = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ProgressText));
            }
        }

        public string ContentTypeDisplay => IsAudio
            ? (IsEnglishGlobal ? "Audio (MP3)" : "Nhạc (MP3)")
            : (IsEnglishGlobal ? "Video (MP4)" : "Video (MP4)");

        public string StatusDisplay
        {
            get
            {
                if (IsEnglishGlobal)
                {
                    return State switch
                    {
                        QueueItemState.Queued => "Queued",
                        QueueItemState.Downloading => string.IsNullOrEmpty(DetailInfo) ? "Downloading..." : $"Downloading ({DetailInfo})",
                        QueueItemState.Processing => "FFmpeg Processing...",
                        QueueItemState.Completed => "Completed",
                        QueueItemState.Cancelled => "Cancelled",
                        QueueItemState.Error => string.IsNullOrEmpty(DetailInfo) ? "Error" : $"Error: {DetailInfo}",
                        _ => ""
                    };
                }
                else
                {
                    return State switch
                    {
                        QueueItemState.Queued => "Đang chờ",
                        QueueItemState.Downloading => string.IsNullOrEmpty(DetailInfo) ? "Đang tải..." : $"Đang tải ({DetailInfo})",
                        QueueItemState.Processing => "Đang xử lý FFmpeg...",
                        QueueItemState.Completed => "Hoàn tất",
                        QueueItemState.Cancelled => "Đã hủy",
                        QueueItemState.Error => string.IsNullOrEmpty(DetailInfo) ? "Lỗi" : $"Lỗi: {DetailInfo}",
                        _ => ""
                    };
                }
            }
        }

        public string ProgressText
        {
            get
            {
                if (State == QueueItemState.Completed) return "100%";
                if (State == QueueItemState.Cancelled) return IsEnglishGlobal ? "Cancelled" : "Đã hủy";
                if (State == QueueItemState.Error) return IsEnglishGlobal ? "Error" : "Lỗi";
                if (IsIndeterminate) return IsEnglishGlobal ? "Processing..." : "Đang xử lý...";
                return $"{Progress:0.0}%";
            }
        }

        public Brush BarColor => State switch
        {
            QueueItemState.Completed => new SolidColorBrush(Color.FromRgb(34, 197, 94)),
            QueueItemState.Cancelled => new SolidColorBrush(Color.FromRgb(245, 158, 11)),
            QueueItemState.Error => new SolidColorBrush(Color.FromRgb(239, 68, 68)),
            _ => new SolidColorBrush(Color.FromRgb(37, 99, 235))
        };

        public void RefreshLanguage()
        {
            OnPropertyChanged(nameof(PlatformDisplay));
            OnPropertyChanged(nameof(ContentTypeDisplay));
            OnPropertyChanged(nameof(StatusDisplay));
            OnPropertyChanged(nameof(ProgressText));
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public partial class MainWindow : Window
    {
        private readonly string _baseDir;
        private readonly string _ytdlpPath;
        private readonly string _ffmpegPath;
        private readonly string _ffprobePath;
        private readonly string _denoPath;
        private readonly string _configPath;

        private string _saveDir;
        private bool _isEnglish;
        private bool _isDarkTheme = true;
        private bool _isLogVisible;
        private bool _depsReady;
        private bool _isInitializing = true;
        private bool _isExpanding;

        private Process? _currentProcess;
        private DownloadQueueItem? _activeQueueItem;
        private bool _isQueueRunning;
        private bool _isCancelled;
        private bool _hasErrors;
        private string _lastError = string.Empty;

        private readonly ObservableCollection<DownloadQueueItem> _queueItems = new();
        private readonly ObservableCollection<PreviewItem> _previewItems = new();

        private static readonly HttpClient Http = CreateHttpClient();

        public MainWindow()
        {
            InitializeComponent();

            _baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _ytdlpPath = Path.Combine(_baseDir, "yt-dlp.exe");
            _ffmpegPath = Path.Combine(_baseDir, "ffmpeg.exe");
            _ffprobePath = Path.Combine(_baseDir, "ffprobe.exe");
            _denoPath = Path.Combine(_baseDir, "deno.exe");
            _configPath = Path.Combine(_baseDir, "config.json");

            _saveDir = GetDefaultWindowsDownloadsPath();

            LoadConfig();
            Directory.CreateDirectory(_saveDir);
            TxtSavePath.Text = _saveDir;

            DgQueue.ItemsSource = _queueItems;
            DgPreview.ItemsSource = _previewItems;

            SetLogVisibility(false);
            ApplyTheme();
            ApplyLanguage();

            Loaded += MainWindow_Loaded;
        }

        private static string GetDefaultWindowsDownloadsPath()
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string downloads = Path.Combine(userProfile, "Downloads");
            return Directory.Exists(downloads) ? downloads : userProfile;
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PowaTool_Downloader/2.2");
            return client;
        }

        // ====================================================================
        // NHẬN DIỆN NỀN TẢNG NGUỒN TẢI
        // ====================================================================
        private static string DetectPlatform(string url, string? extractorHint = null)
        {
            string combined = $"{url} {extractorHint}".ToLowerInvariant();

            if (combined.Contains("music.youtube.com"))
                return "YouTube Music";
            if (combined.Contains("youtube.com") || combined.Contains("youtu.be") || combined.Contains("youtube"))
                return "YouTube";
            if (combined.Contains("tiktok.com") || combined.Contains("tiktok"))
                return "TikTok";
            if (combined.Contains("facebook.com") || combined.Contains("fb.watch") || combined.Contains("fb.com") || combined.Contains("facebook"))
                return "Facebook";
            if (combined.Contains("instagram.com") || combined.Contains("instagram"))
                return "Instagram";
            if (combined.Contains("twitter.com") || combined.Contains("x.com") || combined.Contains("twitter"))
                return "X (Twitter)";
            if (combined.Contains("bilibili.com") || combined.Contains("b23.tv") || combined.Contains("bilibili"))
                return "Bilibili";
            if (combined.Contains("soundcloud.com") || combined.Contains("soundcloud"))
                return "SoundCloud";
            if (combined.Contains("threads.net") || combined.Contains("threads.com") || combined.Contains("threads"))
                return "Threads";
            if (combined.Contains("douyin.com") || combined.Contains("douyin"))
                return "Douyin";
            if (combined.Contains("xiaohongshu.com") || combined.Contains("xhslink.com") || combined.Contains("xiaohongshu"))
                return "Xiaohongshu";
            if (combined.Contains("vimeo.com") || combined.Contains("vimeo"))
                return "Vimeo";
            if (combined.Contains("twitch.tv") || combined.Contains("twitch"))
                return "Twitch";
            if (combined.Contains("dailymotion.com") || combined.Contains("dai.ly") || combined.Contains("dailymotion"))
                return "Dailymotion";
            if (combined.Contains("reddit.com") || combined.Contains("redd.it") || combined.Contains("reddit"))
                return "Reddit";
            if (combined.Contains("pinterest.com") || combined.Contains("pin.it") || combined.Contains("pinterest"))
                return "Pinterest";

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrWhiteSpace(uri.Host))
            {
                string host = uri.Host.ToLowerInvariant();
                if (host.StartsWith("www.")) host = host.Substring(4);
                else if (host.StartsWith("m.")) host = host.Substring(2);

                if (!string.IsNullOrWhiteSpace(host))
                    return char.ToUpperInvariant(host[0]) + host.Substring(1);
            }

            return "OTHER";
        }

        // ====================================================================
        // LƯU & ĐỌC CẤU HÌNH (NGÔN NGỮ, DARK/LIGHT MODE, VỊ TRÍ LƯU FILE)
        // ====================================================================
        private void LoadConfig()
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    string json = File.ReadAllText(_configPath, Encoding.UTF8);
                    var cfg = JsonSerializer.Deserialize<AppConfig>(json);
                    if (cfg != null)
                    {
                        _isEnglish = cfg.IsEnglish;
                        _isDarkTheme = cfg.IsDarkTheme;
                        if (!string.IsNullOrWhiteSpace(cfg.SaveDirectory))
                        {
                            _saveDir = cfg.SaveDirectory;
                        }
                    }
                }
                else
                {
                    string legacyLangFile = Path.Combine(_baseDir, "lang.cfg");
                    if (File.Exists(legacyLangFile))
                    {
                        string saved = File.ReadAllText(legacyLangFile).Trim();
                        _isEnglish = string.Equals(saved, "EN", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch { }
        }

        private void SaveConfig()
        {
            try
            {
                var cfg = new AppConfig
                {
                    IsEnglish = _isEnglish,
                    IsDarkTheme = _isDarkTheme,
                    SaveDirectory = _saveDir
                };
                string json = JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_configPath, json, Encoding.UTF8);
            }
            catch { }
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await EnsureDependenciesAsync(forceUpdate: false);
        }

        private void Window_Closing(object? sender, CancelEventArgs e)
        {
            _isCancelled = true;
            if (_currentProcess != null && !_currentProcess.HasExited)
            {
                try { _currentProcess.Kill(entireProcessTree: true); } catch { }
            }
        }

        // ====================================================================
        // CHUYỂN ĐỔI DARK MODE / LIGHT MODE
        // ====================================================================
        private void BtnTheme_Click(object sender, RoutedEventArgs e)
        {
            _isDarkTheme = !_isDarkTheme;
            SaveConfig();
            ApplyTheme();
            UpdateThemeButtonText();
        }

        private void ApplyTheme()
        {
            if (_isDarkTheme)
            {
                Resources["BgWindowBrush"] = new SolidColorBrush(Color.FromRgb(18, 21, 30));
                Resources["BgCardBrush"] = new SolidColorBrush(Color.FromRgb(26, 31, 46));
                Resources["BgSubCardBrush"] = new SolidColorBrush(Color.FromRgb(18, 21, 30));
                Resources["BgInputBrush"] = new SolidColorBrush(Color.FromRgb(15, 23, 42));
                Resources["BgLogBrush"] = new SolidColorBrush(Color.FromRgb(13, 16, 23));
                Resources["BorderCardBrush"] = new SolidColorBrush(Color.FromRgb(45, 53, 72));
                Resources["BorderInputBrush"] = new SolidColorBrush(Color.FromRgb(51, 65, 85));
                Resources["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(241, 245, 249));
                Resources["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(203, 213, 225));
                Resources["TextMutedBrush"] = new SolidColorBrush(Color.FromRgb(148, 163, 184));
                Resources["GridHeaderBgBrush"] = new SolidColorBrush(Color.FromRgb(15, 23, 42));
                Resources["GridRowAltBrush"] = new SolidColorBrush(Color.FromRgb(22, 27, 40));
            }
            else
            {
                Resources["BgWindowBrush"] = new SolidColorBrush(Color.FromRgb(241, 245, 249));
                Resources["BgCardBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
                Resources["BgSubCardBrush"] = new SolidColorBrush(Color.FromRgb(248, 250, 252));
                Resources["BgInputBrush"] = new SolidColorBrush(Color.FromRgb(248, 250, 252));
                Resources["BgLogBrush"] = new SolidColorBrush(Color.FromRgb(248, 250, 252));
                Resources["BorderCardBrush"] = new SolidColorBrush(Color.FromRgb(203, 213, 225));
                Resources["BorderInputBrush"] = new SolidColorBrush(Color.FromRgb(148, 163, 184));
                Resources["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(15, 23, 42));
                Resources["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(51, 65, 85));
                Resources["TextMutedBrush"] = new SolidColorBrush(Color.FromRgb(100, 116, 139));
                Resources["GridHeaderBgBrush"] = new SolidColorBrush(Color.FromRgb(226, 232, 240));
                Resources["GridRowAltBrush"] = new SolidColorBrush(Color.FromRgb(248, 250, 252));
            }
        }

        private void UpdateThemeButtonText()
        {
            if (_isEnglish)
            {
                BtnTheme.Content = _isDarkTheme ? "Theme: Dark" : "Theme: Light";
                BtnTheme.ToolTip = "Switch between Dark Mode and Light Mode";
            }
            else
            {
                BtnTheme.Content = _isDarkTheme ? "Giao diện: Tối" : "Giao diện: Sáng";
                BtnTheme.ToolTip = "Chuyển đổi giao diện Sáng / Tối";
            }
        }

        // ====================================================================
        // CHUYỂN ĐỔI NGÔN NGỮ: FULL TIẾNG VIỆT <-> FULL TIẾNG ANH
        // ====================================================================
        private void BtnLang_Click(object sender, RoutedEventArgs e)
        {
            _isEnglish = !_isEnglish;
            SaveConfig();
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            DownloadQueueItem.IsEnglishGlobal = _isEnglish;
            foreach (var item in _queueItems)
                item.RefreshLanguage();

            UpdateThemeButtonText();
            UpdateToggleLogButtonText();
            UpdateQueueHeader();
            UpdatePreviewSummary();

            if (_isEnglish)
            {
                Title = "PowaTool - Multi-Platform Media Downloader";
                TxtHeaderSub.Text = "MULTI-PLATFORM MEDIA DOWNLOADER";
                BtnLang.Content = "Language: English";
                BtnLang.ToolTip = "Switch to Vietnamese (Tiếng Việt)";
                BtnUpdateTools.Content = "Update Tools";

                if (!_isInitializing)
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
                BtnPreviewUrl.Content = "Preview";

                TxtLblBatchFmt.Text = "Batch output format:";
                RadBatchVideo.Content = "Video (MP4)";
                RadBatchAudio.Content = "MP3 Audio (with Cover)";
                BtnEditLinks.Content = "Open / Edit links.txt";
                BtnPreviewBatch.Content = "Preview";

                TxtLblBrowser.Text = "Browser with logged-in cookies:";
                BItem4.Content = "Use cookies.txt file (in the same folder as app)";

                TxtLblSavePath.Text = "3. Save Location:";
                BtnBrowseSave.Content = "Browse...";
                BtnOpenSaveFolder.Content = "Open Folder";

                TxtLblQuality.Text = "4. Video Resolution & Extras:";
                QItem0.Content = "Best Available";
                QItem1.Content = "Max 1080p (Full HD)";
                QItem2.Content = "Max 720p (HD)";
                QItem3.Content = "Max 480p (SD)";
                QItem4.Content = "Custom Stream ID (-F)";
                ChkSubs.Content = "Download VI/EN Subtitles (.srt)";
                ChkSponsorBlock.Content = "SponsorBlock Ad Removal";
                TxtCustomFmt.ToolTip = "Enter format code, e.g. 137+140 or 22";
                BtnScanFormats.Content = "Scan Formats (-F)";

                BtnAddAndStart.Content = "ADD TO QUEUE & DOWNLOAD";
                BtnAddToQueue.Content = "Add to Queue Only";
                BtnCancel.Content = "Cancel";

                TxtPreviewHeader.Text = "Link Content Preview:";
                ChkPreviewSelectAll.Content = "Select All";
                BtnClosePreview.Content = "Close Preview";
                ColPrevIndex.Header = "#";
                ColPrevTitle.Header = "Content Title";
                ColPrevDuration.Header = "Duration";
                BtnAddPreviewSelected.Content = "Add Selected to Queue";
                BtnAddPreviewAndStart.Content = "Add & Download Now";

                BtnStartQueue.Content = "Start Queue";
                BtnDeleteSelected.Content = "Delete Selected";
                BtnDeleteSelected.ToolTip = "Delete selected rows (hold Ctrl + click to pick non-contiguous items)";
                BtnClearDone.Content = "Clear Completed";
                BtnClearQueue.Content = "Clear All";
                ColQueueIndex.Header = "#";
                ColQueueTitle.Header = "Title";
                ColQueuePlatform.Header = "Platform";
                ColQueueType.Header = "Content Type";
                ColQueueStatus.Header = "Status";
                ColQueueProgress.Header = "Download Progress";

                TxtLogHeader.Text = "Process Log:";
                BtnClearLog.Content = "Clear Log";
            }
            else
            {
                Title = "PowaTool - Công cụ tải media đa nền tảng";
                TxtHeaderSub.Text = "CÔNG CỤ TẢI MEDIA ĐA NỀN TẢNG";
                BtnLang.Content = "Ngôn ngữ: Tiếng Việt";
                BtnLang.ToolTip = "Chuyển sang tiếng Anh (English)";
                BtnUpdateTools.Content = "Cập nhật công cụ";

                if (!_isInitializing)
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
                BtnPreviewUrl.Content = "Xem trước";

                TxtLblBatchFmt.Text = "Định dạng tải hàng loạt:";
                RadBatchVideo.Content = "Video (MP4)";
                RadBatchAudio.Content = "Nhạc MP3 (kèm ảnh bìa)";
                BtnEditLinks.Content = "Mở / Sửa links.txt";
                BtnPreviewBatch.Content = "Xem trước";

                TxtLblBrowser.Text = "Trình duyệt lấy Cookie đăng nhập:";
                BItem4.Content = "Dùng tệp cookies.txt (đặt cùng thư mục phần mềm)";

                TxtLblSavePath.Text = "3. Vị trí lưu file:";
                BtnBrowseSave.Content = "Chọn thư mục...";
                BtnOpenSaveFolder.Content = "Mở thư mục";

                TxtLblQuality.Text = "4. Độ phân giải & Tiện ích Video:";
                QItem0.Content = "Cao nhất có sẵn";
                QItem1.Content = "Tối đa 1080p (Full HD)";
                QItem2.Content = "Tối đa 720p (HD)";
                QItem3.Content = "Tối đa 480p (SD)";
                QItem4.Content = "Tùy chọn mã luồng (-F)";
                ChkSubs.Content = "Tải phụ đề Việt/Anh (.srt)";
                ChkSponsorBlock.Content = "Lọc quảng cáo SponsorBlock";
                TxtCustomFmt.ToolTip = "Nhập mã định dạng, ví dụ: 137+140 hoặc 22";
                BtnScanFormats.Content = "Quét mã luồng (-F)";

                BtnAddAndStart.Content = "THÊM VÀO HÀNG CHỜ & TẢI NGAY";
                BtnAddToQueue.Content = "Chỉ thêm vào hàng chờ";
                BtnCancel.Content = "Hủy tải";

                TxtPreviewHeader.Text = "Xem trước nội dung trong liên kết:";
                ChkPreviewSelectAll.Content = "Chọn tất cả";
                BtnClosePreview.Content = "Đóng xem trước";
                ColPrevIndex.Header = "STT";
                ColPrevTitle.Header = "Tiêu đề nội dung";
                ColPrevDuration.Header = "Thời lượng";
                BtnAddPreviewSelected.Content = "Thêm mục đã chọn vào hàng chờ";
                BtnAddPreviewAndStart.Content = "Thêm & Tải ngay";

                BtnStartQueue.Content = "Tải hàng chờ";
                BtnDeleteSelected.Content = "Xóa mục đã chọn";
                BtnDeleteSelected.ToolTip = "Xóa các dòng đã chọn (giữ Ctrl + nhấp chuột để chọn các mục rời rạc)";
                BtnClearDone.Content = "Xóa mục đã xong";
                BtnClearQueue.Content = "Xóa tất cả";
                ColQueueIndex.Header = "STT";
                ColQueueTitle.Header = "Tiêu đề";
                ColQueuePlatform.Header = "Nền tảng";
                ColQueueType.Header = "Loại nội dung";
                ColQueueStatus.Header = "Trạng thái";
                ColQueueProgress.Header = "Tiến trình tải file";

                TxtLogHeader.Text = "Nhật ký tiến trình:";
                BtnClearLog.Content = "Xóa nhật ký";
            }
        }

        // ====================================================================
        // CHỌN VỊ TRÍ LƯU FILE & MỞ THƯ MỤC LƯU
        // ====================================================================
        private void BtnBrowseSave_Click(object sender, RoutedEventArgs e)
        {
            string? selectedFolder = PickFolder(_saveDir);
            if (!string.IsNullOrWhiteSpace(selectedFolder))
            {
                _saveDir = selectedFolder;
                Directory.CreateDirectory(_saveDir);
                TxtSavePath.Text = _saveDir;
                SaveConfig();
            }
        }

        private void BtnOpenSaveFolder_Click(object sender, RoutedEventArgs e)
        {
            Directory.CreateDirectory(_saveDir);
            Process.Start(new ProcessStartInfo("explorer.exe", _saveDir) { UseShellExecute = true });
        }

        private string? PickFolder(string initialDir)
        {
            var openFolderType = Type.GetType("Microsoft.Win32.OpenFolderDialog, PresentationFramework");
            if (openFolderType != null)
            {
                dynamic dlg = Activator.CreateInstance(openFolderType)!;
                dlg.Title = _isEnglish ? "Select Save Folder" : "Chọn thư mục lưu file";
                if (Directory.Exists(initialDir))
                    dlg.InitialDirectory = initialDir;
                if (dlg.ShowDialog() == true)
                    return dlg.FolderName;
                return null;
            }

            var fallback = new Microsoft.Win32.OpenFileDialog
            {
                Title = _isEnglish ? "Select Save Folder" : "Chọn thư mục lưu file",
                InitialDirectory = Directory.Exists(initialDir) ? initialDir : GetDefaultWindowsDownloadsPath(),
                ValidateNames = false,
                CheckFileExists = false,
                CheckPathExists = true,
                FileName = _isEnglish ? "Select This Folder" : "Chọn thư mục này"
            };

            if (fallback.ShowDialog() == true)
            {
                return Path.GetDirectoryName(fallback.FileName);
            }
            return null;
        }

        // ====================================================================
        // ẨN / HIỆN KHUNG NHẬT KÝ TIẾN TRÌNH
        // ====================================================================
        private void BtnToggleLog_Click(object sender, RoutedEventArgs e)
        {
            SetLogVisibility(!_isLogVisible);
        }

        private void SetLogVisibility(bool visible)
        {
            _isLogVisible = visible;
            BorderLog.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (visible) TxtLog.ScrollToEnd();
            UpdateToggleLogButtonText();
        }

        private void UpdateToggleLogButtonText()
        {
            if (_isEnglish)
                BtnToggleLog.Content = _isLogVisible ? "Hide Log" : "Show Log";
            else
                BtnToggleLog.Content = _isLogVisible ? "Ẩn nhật ký" : "Hiện nhật ký";
        }

        // ====================================================================
        // KIỂM TRA, TẢI VÀ CẬP NHẬT THÀNH PHẦN CỦA TOOL
        // ====================================================================
        private async Task EnsureDependenciesAsync(bool forceUpdate)
        {
            _isInitializing = true;
            SetToolActionButtonsEnabled(false);

            try
            {
                bool needYtdlp = !File.Exists(_ytdlpPath);
                bool needFfmpeg = forceUpdate || !File.Exists(_ffmpegPath) || !File.Exists(_ffprobePath);
                bool needDeno = forceUpdate || !File.Exists(_denoPath);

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
            }
            catch (Exception ex)
            {
                TxtDepStatus.Text = (_isEnglish ? "Error downloading tool components: " : "Lỗi tải thành phần của tool: ") + ex.Message;
                TxtDepStatus.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
                AppendLog((_isEnglish ? "[ERROR] " : "[LỖI] ") + ex.Message);
            }
            finally
            {
                _isInitializing = false;
                SetToolActionButtonsEnabled(true);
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
                    TxtDepStatus.Text = (_isEnglish ? "Downloading component: " : "Đang tải thành phần: ") +
                                        $"{pct:0.0}% ({totalRead / 1048576.0:0.0} / {totalBytes.Value / 1048576.0:0.0} MB)";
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
                TxtDepStatus.Text = _isEnglish ? "Extracting package..." : "Đang giải nén gói thành phần...";

                await Task.Run(() =>
                {
                    string extractDir = Path.Combine(tempDir, "extracted");
                    ZipFile.ExtractToDirectory(zipPath, extractDir, true);

                    foreach (string exeName in targetExeNames)
                    {
                        string[] found = Directory.GetFiles(extractDir, exeName, SearchOption.AllDirectories);
                        if (found.Length > 0)
                            File.Copy(found[0], Path.Combine(_baseDir, exeName), overwrite: true);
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
        // SỰ KIỆN GIAO DIỆN CƠ BẢN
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

            bool isAudioOnly = IsCurrentModeAudio();
            PanelVideoOptions.Visibility = isAudioOnly ? Visibility.Collapsed : Visibility.Visible;
        }

        private bool IsCurrentModeAudio()
        {
            int mode = CmbMode.SelectedIndex;
            return mode == 1 || mode == 3 || mode == 5 || (mode == 7 && RadBatchAudio.IsChecked == true);
        }

        private void BtnPaste_Click(object sender, RoutedEventArgs e)
        {
            if (Clipboard.ContainsText())
                TxtUrl.Text = Clipboard.GetText().Trim();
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
            BtnScanFormats.IsEnabled = false;
            AppendLog($"\n--- {(_isEnglish ? "Scanning formats for" : "Quét định dạng cho")}: {url} ---");

            try
            {
                var args = new List<string> { "--no-playlist", "--encoding", "utf-8", "-F" };
                if (CmbMode.SelectedIndex == 6) AddCookieArgs(args, CmbBrowser.SelectedIndex);
                args.Add(url);

                await RunSimpleProcessAsync(_ytdlpPath, args);
            }
            finally
            {
                BtnScanFormats.IsEnabled = true;
            }
        }

        // ====================================================================
        // XEM TRƯỚC NỘI DUNG TRONG LINK (PREVIEW)
        // ====================================================================
        private async void BtnPreview_Click(object sender, RoutedEventArgs e)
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
                    _isEnglish ? "Please enter a link to preview!" : "Bạn chưa nhập đường dẫn cần xem trước!",
                    _isEnglish ? "Notice" : "Thông báo",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                TxtUrl.Focus();
                return;
            }

            if (mode == 7)
            {
                linksFile = EnsureLinksFileExists();
                bool hasValid = File.ReadAllLines(linksFile).Any(l => !string.IsNullOrWhiteSpace(l) && !l.TrimStart().StartsWith("#"));
                if (!hasValid)
                {
                    MessageBox.Show(
                        _isEnglish ? "links.txt has no valid links. Paste links and save the file first!" : "Tệp links.txt chưa có đường dẫn hợp lệ nào. Hãy dán liên kết và lưu lại!",
                        _isEnglish ? "Empty links.txt" : "Tệp links.txt trống",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    Process.Start(new ProcessStartInfo("notepad.exe", linksFile) { UseShellExecute = true });
                    return;
                }
            }

            BtnPreviewUrl.IsEnabled = false;
            BtnPreviewBatch.IsEnabled = false;
            _previewItems.Clear();
            BorderPreview.Visibility = Visibility.Visible;
            ChkPreviewSelectAll.IsChecked = true;
            TxtPreviewSummary.Text = _isEnglish ? "Fetching content list from link..." : "Đang lấy danh sách nội dung từ liên kết...";

            try
            {
                var args = new List<string>
                {
                    "--flat-playlist",
                    "--dump-json",
                    "--no-warnings",
                    "--ignore-errors",
                    "--encoding",
                    "utf-8"
                };

                if (mode == 6) AddCookieArgs(args, CmbBrowser.SelectedIndex);

                if (mode == 7)
                {
                    args.Add("-a");
                    args.Add(linksFile);
                }
                else
                {
                    args.Add(url);
                }

                int idx = 1;
                await RunJsonLinesProcessAsync(_ytdlpPath, args, jsonLine =>
                {
                    var item = ParsePreviewJson(jsonLine, idx, url);
                    if (item != null && !IsUnavailableEntry(item.Title))
                    {
                        item.PropertyChanged += PreviewItem_PropertyChanged;
                        _previewItems.Add(item);
                        idx++;
                        UpdatePreviewSummary();
                    }
                });

                if (_previewItems.Count == 0)
                {
                    TxtPreviewSummary.Text = _isEnglish
                        ? "Could not extract items. Check the link or open Process Log for details."
                        : "Không lấy được danh sách nội dung. Hãy kiểm tra liên kết hoặc mở Nhật ký để xem chi tiết.";
                }
                else
                {
                    UpdatePreviewSummary();
                }
            }
            finally
            {
                BtnPreviewUrl.IsEnabled = true;
                BtnPreviewBatch.IsEnabled = true;
            }
        }

        private void PreviewItem_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(PreviewItem.IsSelected))
            {
                ChkPreviewSelectAll.IsChecked = _previewItems.Count > 0 && _previewItems.All(x => x.IsSelected);
                UpdatePreviewSummary();
            }
        }

        private static bool IsUnavailableEntry(string title)
        {
            return string.Equals(title, "[Private video]", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(title, "[Deleted video]", StringComparison.OrdinalIgnoreCase);
        }

        private static PreviewItem? ParsePreviewJson(string jsonLine, int index, string fallbackUrl)
        {
            try
            {
                using var doc = JsonDocument.Parse(jsonLine);
                var root = doc.RootElement;

                string title = root.TryGetProperty("title", out var tProp) && tProp.ValueKind == JsonValueKind.String
                    ? tProp.GetString() ?? $"Item #{index}"
                    : $"Item #{index}";

                string ieKey = string.Empty;
                if (root.TryGetProperty("extractor_key", out var ekProp) && ekProp.ValueKind == JsonValueKind.String)
                    ieKey = ekProp.GetString() ?? string.Empty;
                else if (root.TryGetProperty("ie_key", out var ieProp) && ieProp.ValueKind == JsonValueKind.String)
                    ieKey = ieProp.GetString() ?? string.Empty;

                string itemUrl = string.Empty;
                if (root.TryGetProperty("webpage_url", out var wpProp) && wpProp.ValueKind == JsonValueKind.String)
                    itemUrl = wpProp.GetString() ?? string.Empty;
                else if (root.TryGetProperty("url", out var uProp) && uProp.ValueKind == JsonValueKind.String)
                    itemUrl = uProp.GetString() ?? string.Empty;

                if (!itemUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    string id = root.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.String
                        ? idProp.GetString() ?? string.Empty
                        : string.Empty;

                    if (!string.IsNullOrEmpty(id) &&
                        (ieKey.Contains("Youtube", StringComparison.OrdinalIgnoreCase) ||
                         fallbackUrl.Contains("youtu", StringComparison.OrdinalIgnoreCase)))
                    {
                        itemUrl = "https://www.youtube.com/watch?v=" + id;
                    }
                    else
                    {
                        itemUrl = fallbackUrl;
                    }
                }

                string durationText = "--";
                if (root.TryGetProperty("duration", out var dProp) && dProp.ValueKind == JsonValueKind.Number && dProp.TryGetDouble(out double sec) && sec > 0)
                {
                    var ts = TimeSpan.FromSeconds(sec);
                    durationText = ts.TotalHours >= 1
                        ? $"{(int)ts.TotalHours}:{ts.Minutes:D2}:{ts.Seconds:D2}"
                        : $"{ts.Minutes:D2}:{ts.Seconds:D2}";
                }

                return new PreviewItem
                {
                    Index = index,
                    Title = title,
                    Url = itemUrl,
                    Duration = durationText,
                    ExtractorHint = ieKey,
                    IsSelected = true
                };
            }
            catch
            {
                return null;
            }
        }

        private void ChkPreviewSelectAll_Click(object sender, RoutedEventArgs e)
        {
            bool check = ChkPreviewSelectAll.IsChecked == true;
            foreach (var item in _previewItems)
                item.IsSelected = check;
            UpdatePreviewSummary();
        }

        private void BtnClosePreview_Click(object sender, RoutedEventArgs e)
        {
            BorderPreview.Visibility = Visibility.Collapsed;
        }

        private void UpdatePreviewSummary()
        {
            int total = _previewItems.Count;
            int selected = _previewItems.Count(x => x.IsSelected);
            TxtPreviewSummary.Text = _isEnglish
                ? $"Found {total} item(s) — Selected: {selected}"
                : $"Tìm thấy {total} mục — Đã chọn: {selected}";
        }

        private void BtnAddPreviewSelected_Click(object sender, RoutedEventArgs e)
        {
            AddSelectedPreviewItemsToQueue(autoStart: false);
        }

        private void BtnAddPreviewAndStart_Click(object sender, RoutedEventArgs e)
        {
            AddSelectedPreviewItemsToQueue(autoStart: true);
        }

        private async void AddSelectedPreviewItemsToQueue(bool autoStart)
        {
            var selected = _previewItems.Where(x => x.IsSelected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show(
                    _isEnglish ? "Please tick at least one item to add!" : "Vui lòng chọn ít nhất 1 mục để thêm vào hàng chờ!",
                    _isEnglish ? "Notice" : "Thông báo",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bool isAudio = IsCurrentModeAudio();
            string fmt = GetFormatString();
            bool useSubs = ChkSubs.IsChecked == true;
            bool useSb = ChkSponsorBlock.IsChecked == true;
            int cookieIdx = CmbMode.SelectedIndex == 6 ? CmbBrowser.SelectedIndex : -1;

            foreach (var p in selected)
            {
                _queueItems.Add(new DownloadQueueItem
                {
                    Index = _queueItems.Count + 1,
                    Title = p.Title,
                    PlatformKey = DetectPlatform(p.Url, p.ExtractorHint),
                    Url = p.Url,
                    IsAudio = isAudio,
                    IsPlaylist = false,
                    FormatString = fmt,
                    UseSubs = useSubs,
                    UseSponsorBlock = useSb,
                    CookieBrowserIndex = cookieIdx,
                    State = QueueItemState.Queued
                });
            }

            ReindexQueue();
            BorderPreview.Visibility = Visibility.Collapsed;

            if (autoStart && !_isQueueRunning)
                await ProcessQueueAsync();
        }

        // ====================================================================
        // QUẢN LÝ & THỰC THI HÀNG CHỜ TẢI FILE (TỰ TÁCH BÀI TRONG PLAYLIST)
        // ====================================================================
        private async void BtnAddAndStart_Click(object sender, RoutedEventArgs e)
        {
            bool added = await EnqueueFromMainInputsAsync();
            if (added && !_isQueueRunning)
                await ProcessQueueAsync();
        }

        private async void BtnAddToQueue_Click(object sender, RoutedEventArgs e)
        {
            await EnqueueFromMainInputsAsync();
        }

        private static bool IsLikelyPlaylistUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            string lower = url.ToLowerInvariant();
            return lower.Contains("/playlist?") ||
                   lower.Contains("/playlist/") ||
                   lower.Contains("youtube.com/playlist") ||
                   lower.Contains("music.youtube.com/playlist") ||
                   (lower.Contains("soundcloud.com/") && lower.Contains("/sets/")) ||
                   lower.Contains("bilibili.com/medialist/") ||
                   lower.Contains("bilibili.com/cheese/");
        }

        private async Task<bool> EnqueueFromMainInputsAsync()
        {
            if (!File.Exists(_ytdlpPath))
            {
                await EnsureDependenciesAsync(forceUpdate: false);
                if (!File.Exists(_ytdlpPath)) return false;
            }

            int mode = CmbMode.SelectedIndex;
            string url = TxtUrl.Text.Trim().Trim('"');
            bool isAudio = IsCurrentModeAudio();
            string fmt = GetFormatString();
            bool useSubs = ChkSubs.IsChecked == true;
            bool useSb = ChkSponsorBlock.IsChecked == true;
            int cookieIdx = mode == 6 ? CmbBrowser.SelectedIndex : -1;

            if (mode == 7)
            {
                string linksFile = EnsureLinksFileExists();
                var validLinks = File.ReadAllLines(linksFile)
                    .Select(l => l.Trim())
                    .Where(l => !string.IsNullOrEmpty(l) && !l.StartsWith("#"))
                    .ToList();

                if (validLinks.Count == 0)
                {
                    MessageBox.Show(
                        _isEnglish ? "No valid links found in links.txt. Paste links and save the file!" : "Tệp links.txt chưa có đường dẫn hợp lệ nào. Hãy dán liên kết vào và lưu lại!",
                        _isEnglish ? "links.txt is empty" : "Tệp links.txt trống",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    Process.Start(new ProcessStartInfo("notepad.exe", linksFile) { UseShellExecute = true });
                    return false;
                }

                int beforeCount = _queueItems.Count;
                foreach (string link in validLinks)
                {
                    if (IsLikelyPlaylistUrl(link))
                    {
                        int expanded = await ExpandPlaylistToQueueAsync(link, isAudio, fmt, useSubs, useSb, -1);
                        if (expanded == 0)
                        {
                            _queueItems.Add(new DownloadQueueItem
                            {
                                Index = _queueItems.Count + 1,
                                Title = link,
                                PlatformKey = DetectPlatform(link),
                                Url = link,
                                IsAudio = isAudio,
                                IsPlaylist = false,
                                FormatString = fmt,
                                UseSubs = useSubs,
                                UseSponsorBlock = useSb,
                                CookieBrowserIndex = -1,
                                State = QueueItemState.Queued
                            });
                            ReindexQueue();
                        }
                    }
                    else
                    {
                        _queueItems.Add(new DownloadQueueItem
                        {
                            Index = _queueItems.Count + 1,
                            Title = link,
                            PlatformKey = DetectPlatform(link),
                            Url = link,
                            IsAudio = isAudio,
                            IsPlaylist = false,
                            FormatString = fmt,
                            UseSubs = useSubs,
                            UseSponsorBlock = useSb,
                            CookieBrowserIndex = -1,
                            State = QueueItemState.Queued
                        });
                        ReindexQueue();
                    }
                }

                return _queueItems.Count > beforeCount;
            }

            if (string.IsNullOrWhiteSpace(url))
            {
                MessageBox.Show(
                    _isEnglish ? "Please enter a link to download!" : "Bạn chưa nhập đường dẫn cần tải!",
                    _isEnglish ? "Notice" : "Thông báo",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                TxtUrl.Focus();
                return false;
            }

            TxtUrl.Clear();

            // Tự động tách danh sách phát thành từng bài riêng lẻ trong hàng chờ
            bool isPlaylistTarget = (mode == 2 || mode == 3) || IsLikelyPlaylistUrl(url);
            if (isPlaylistTarget)
            {
                int addedCount = await ExpandPlaylistToQueueAsync(url, isAudio, fmt, useSubs, useSb, cookieIdx);
                if (addedCount > 0)
                    return true;

                _queueItems.Add(new DownloadQueueItem
                {
                    Index = _queueItems.Count + 1,
                    Title = url,
                    PlatformKey = DetectPlatform(url),
                    Url = url,
                    IsAudio = isAudio,
                    IsPlaylist = true,
                    FormatString = fmt,
                    UseSubs = useSubs,
                    UseSponsorBlock = useSb,
                    CookieBrowserIndex = cookieIdx,
                    State = QueueItemState.Queued
                });
                ReindexQueue();
                return true;
            }

            _queueItems.Add(new DownloadQueueItem
            {
                Index = _queueItems.Count + 1,
                Title = url,
                PlatformKey = DetectPlatform(url),
                Url = url,
                IsAudio = isAudio,
                IsPlaylist = false,
                FormatString = fmt,
                UseSubs = useSubs,
                UseSponsorBlock = useSb,
                CookieBrowserIndex = cookieIdx,
                State = QueueItemState.Queued
            });

            ReindexQueue();
            return true;
        }

        private async Task<int> ExpandPlaylistToQueueAsync(string playlistUrl, bool isAudio, string fmt, bool useSubs, bool useSb, int cookieIdx)
        {
            _isExpanding = true;
            SetToolActionButtonsEnabled(false);
            UpdateQueueHeader();

            int addedCount = 0;
            try
            {
                var args = new List<string>
                {
                    "--flat-playlist",
                    "--dump-json",
                    "--no-warnings",
                    "--ignore-errors",
                    "--encoding",
                    "utf-8"
                };

                if (cookieIdx >= 0) AddCookieArgs(args, cookieIdx);
                args.Add(playlistUrl);

                int idx = 1;
                await RunJsonLinesProcessAsync(_ytdlpPath, args, jsonLine =>
                {
                    var parsed = ParsePreviewJson(jsonLine, idx, playlistUrl);
                    if (parsed != null)
                    {
                        idx++;
                        if (IsUnavailableEntry(parsed.Title))
                        {
                            AppendLog($"{(_isEnglish ? "[SKIPPED] Unavailable item:" : "[BỎ QUA] Mục không khả dụng:")} {parsed.Title}");
                            return;
                        }

                        _queueItems.Add(new DownloadQueueItem
                        {
                            Index = _queueItems.Count + 1,
                            Title = parsed.Title,
                            PlatformKey = DetectPlatform(parsed.Url, parsed.ExtractorHint),
                            Url = parsed.Url,
                            IsAudio = isAudio,
                            IsPlaylist = false,
                            FormatString = fmt,
                            UseSubs = useSubs,
                            UseSponsorBlock = useSb,
                            CookieBrowserIndex = cookieIdx,
                            State = QueueItemState.Queued
                        });
                        addedCount++;
                        ReindexQueue();
                    }
                });
            }
            finally
            {
                _isExpanding = false;
                SetToolActionButtonsEnabled(true);
                UpdateQueueHeader();
            }

            return addedCount;
        }

        private async void BtnStartQueue_Click(object sender, RoutedEventArgs e)
        {
            if (!_isQueueRunning)
                await ProcessQueueAsync();
        }

        private void BtnDeleteSelected_Click(object sender, RoutedEventArgs e)
        {
            DeleteSelectedQueueItems();
        }

        private void DgQueue_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Delete && DgQueue.SelectedItems.Count > 0)
            {
                e.Handled = true;
                DeleteSelectedQueueItems();
            }
        }

        private void DeleteSelectedQueueItems()
        {
            var selectedItems = DgQueue.SelectedItems.Cast<DownloadQueueItem>().ToList();
            if (selectedItems.Count == 0)
            {
                MessageBox.Show(
                    _isEnglish
                        ? "Please select at least one item in the queue (hold Ctrl + click to select multiple non-contiguous items)."
                        : "Vui lòng chọn ít nhất một mục trong hàng chờ (giữ Ctrl + nhấp chuột để chọn nhiều mục rời rạc).",
                    _isEnglish ? "Notice" : "Thông báo",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            bool skippedActive = false;
            foreach (var item in selectedItems)
            {
                if (item == _activeQueueItem || item.State == QueueItemState.Downloading || item.State == QueueItemState.Processing)
                {
                    skippedActive = true;
                    continue;
                }
                _queueItems.Remove(item);
            }

            ReindexQueue();

            if (skippedActive)
            {
                MessageBox.Show(
                    _isEnglish
                        ? "The currently downloading item cannot be removed while active (cancel it first). Other selected items were removed."
                        : "Không thể xóa mục đang tải trực tiếp (hãy bấm Hủy tải trước). Các mục đã chọn khác đã được xóa.",
                    _isEnglish ? "Notice" : "Thông báo",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnClearDone_Click(object sender, RoutedEventArgs e)
        {
            var toRemove = _queueItems.Where(x =>
                x.State == QueueItemState.Completed ||
                x.State == QueueItemState.Cancelled ||
                x.State == QueueItemState.Error).ToList();

            foreach (var item in toRemove)
                _queueItems.Remove(item);

            ReindexQueue();
        }

        private void BtnClearQueue_Click(object sender, RoutedEventArgs e)
        {
            if (_isQueueRunning)
            {
                MessageBox.Show(
                    _isEnglish ? "Please cancel the active download before clearing all items." : "Vui lòng hủy tiến trình đang tải trước khi xóa toàn bộ hàng chờ.",
                    _isEnglish ? "Notice" : "Thông báo",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            _queueItems.Clear();
            ReindexQueue();
        }

        private void ReindexQueue()
        {
            for (int i = 0; i < _queueItems.Count; i++)
                _queueItems[i].Index = i + 1;
            UpdateQueueHeader();
        }

        private void UpdateQueueHeader()
        {
            int count = _queueItems.Count;
            if (_isExpanding)
            {
                TxtQueueHeader.Text = _isEnglish
                    ? $"Download Queue (expanding playlist: {count} item(s)...)"
                    : $"Hàng chờ tải file (đang tách danh sách phát: {count} mục...)";
            }
            else
            {
                TxtQueueHeader.Text = _isEnglish
                    ? $"Download Queue ({count} item(s))"
                    : $"Hàng chờ tải file ({count} mục)";
            }
        }

        private async Task ProcessQueueAsync()
        {
            if (!File.Exists(_ytdlpPath))
            {
                await EnsureDependenciesAsync(forceUpdate: false);
                if (!File.Exists(_ytdlpPath)) return;
            }

            if (!_queueItems.Any(x => x.State == QueueItemState.Queued))
            {
                MessageBox.Show(
                    _isEnglish ? "No queued items waiting to download!" : "Không có mục nào đang chờ trong hàng chờ!",
                    _isEnglish ? "Notice" : "Thông báo",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _isQueueRunning = true;
            _isCancelled = false;
            BtnCancel.IsEnabled = true;
            BtnStartQueue.IsEnabled = false;

            // Tự động mở khung Nhật ký khi bắt đầu tải file
            SetLogVisibility(true);

            try
            {
                while (!_isCancelled)
                {
                    var nextItem = _queueItems.FirstOrDefault(x => x.State == QueueItemState.Queued);
                    if (nextItem == null) break;

                    _activeQueueItem = nextItem;
                    _hasErrors = false;
                    _lastError = string.Empty;

                    nextItem.State = QueueItemState.Downloading;
                    nextItem.IsIndeterminate = true;
                    nextItem.Progress = 0;
                    nextItem.DetailInfo = string.Empty;

                    Directory.CreateDirectory(_saveDir);
                    List<string> args = BuildItemArguments(nextItem);

                    AppendLog("\n====================================================");
                    AppendLog($"{(_isEnglish ? "Downloading item" : "Đang tải mục")} #{nextItem.Index} [{nextItem.PlatformDisplay}]: {nextItem.Title}");

                    int exitCode = await RunYtDlpDownloadAsync(args);

                    nextItem.IsIndeterminate = false;
                    if (_isCancelled)
                    {
                        nextItem.State = QueueItemState.Cancelled;
                        nextItem.DetailInfo = string.Empty;
                        AppendLog(_isEnglish ? "[CANCELLED] Queue stopped by user." : "[ĐÃ HỦY] Người dùng đã dừng hàng chờ tải.");
                        break;
                    }
                    else if (exitCode == 0 && !_hasErrors)
                    {
                        nextItem.Progress = 100;
                        nextItem.DetailInfo = string.Empty;
                        nextItem.State = QueueItemState.Completed;
                        AppendLog($"{(_isEnglish ? "[COMPLETED]" : "[HOÀN TẤT]")} #{nextItem.Index}: {nextItem.Title}");
                    }
                    else
                    {
                        nextItem.State = QueueItemState.Error;
                        nextItem.DetailInfo = _lastError;
                    }
                }
            }
            finally
            {
                _activeQueueItem = null;
                _isQueueRunning = false;
                BtnCancel.IsEnabled = false;
                BtnStartQueue.IsEnabled = true;

                // Tự động ẩn khung Nhật ký sau khi tải xong
                SetLogVisibility(false);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (_isQueueRunning)
            {
                _isCancelled = true;
                if (_currentProcess != null && !_currentProcess.HasExited)
                {
                    try { _currentProcess.Kill(entireProcessTree: true); } catch { }
                }
            }
        }

        private List<string> BuildItemArguments(DownloadQueueItem item)
        {
            var args = new List<string>
            {
                "--newline",
                "--progress",
                "--no-warnings",
                "--encoding",
                "utf-8"
            };

            if (item.CookieBrowserIndex >= 0)
                AddCookieArgs(args, item.CookieBrowserIndex);

            if (item.IsPlaylist)
                args.Add("--ignore-errors");
            else
                args.Add("--no-playlist");

            if (item.IsAudio)
            {
                args.Add("-x");
                args.Add("--audio-format");
                args.Add("mp3");
                args.Add("--audio-quality");
                args.Add("0");
                args.Add("--embed-thumbnail");
                args.Add("--add-metadata");
            }
            else
            {
                args.Add("-f");
                args.Add(item.FormatString);

                if (item.UseSubs)
                {
                    args.Add("--write-subs");
                    args.Add("--write-auto-subs");
                    args.Add("--sub-langs");
                    args.Add("vi.*,en.*");
                    args.Add("--convert-subs");
                    args.Add("srt");
                }

                if (item.UseSponsorBlock)
                {
                    args.Add("--sponsorblock-remove");
                    args.Add("sponsor,intro,outro,selfpromo,interaction");
                }

                args.Add("--merge-output-format");
                args.Add("mp4");
            }

            // Lưu trực tiếp vào thư mục _saveDir, không tạo thư mục con theo nền tảng
            string outputTemplate = Path.Combine(_saveDir, "%(title).150s.%(ext)s");
            args.Add("-o");
            args.Add(outputTemplate);
            args.Add(item.Url);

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

        private static void AddCookieArgs(List<string> args, int browserIndex)
        {
            switch (browserIndex)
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
        // CHẠY TIẾN TRÌNH & BÓC TÁCH TIẾN ĐỘ (UTF-8)
        // ====================================================================
        private async Task<int> RunYtDlpDownloadAsync(List<string> arguments)
        {
            var psi = CreateUtf8ProcessStartInfo(_ytdlpPath, arguments);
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
            var psi = CreateUtf8ProcessStartInfo(exePath, arguments);
            using var proc = new Process { StartInfo = psi };
            proc.OutputDataReceived += (_, e) => { if (e.Data != null) Dispatcher.Invoke(() => AppendLog(e.Data)); };
            proc.ErrorDataReceived += (_, e) => { if (e.Data != null) Dispatcher.Invoke(() => AppendLog(e.Data)); };

            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            await proc.WaitForExitAsync();
        }

        private async Task RunJsonLinesProcessAsync(string exePath, IEnumerable<string> arguments, Action<string> onJsonLine)
        {
            var psi = CreateUtf8ProcessStartInfo(exePath, arguments);
            using var proc = new Process { StartInfo = psi };
            proc.OutputDataReceived += (_, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data))
                {
                    string line = e.Data.Trim();
                    if (line.StartsWith("{"))
                        Dispatcher.Invoke(() => onJsonLine(line));
                    else
                        Dispatcher.Invoke(() => AppendLog(line));
                }
            };
            proc.ErrorDataReceived += (_, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data))
                    Dispatcher.Invoke(() => AppendLog(e.Data));
            };

            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            await proc.WaitForExitAsync();
        }

        private ProcessStartInfo CreateUtf8ProcessStartInfo(string exePath, IEnumerable<string> arguments)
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

            return psi;
        }

        private void ParseOutputLine(string line)
        {
            AppendLog(line);
            var item = _activeQueueItem;
            if (item == null) return;

            var mDest = Regex.Match(line, @"^\[download\] Destination:\s*(.+)$");
            if (mDest.Success)
            {
                string fileName = Path.GetFileNameWithoutExtension(mDest.Groups[1].Value.Trim());
                if (!string.IsNullOrWhiteSpace(fileName))
                {
                    fileName = Regex.Replace(fileName, @"\.f\d+$", "");
                    item.Title = fileName;
                }
                return;
            }

            var mAlready = Regex.Match(line, @"^\[download\]\s+(.+?)\s+has already been downloaded");
            if (mAlready.Success)
            {
                string fileName = Path.GetFileNameWithoutExtension(mAlready.Groups[1].Value.Trim());
                if (!string.IsNullOrWhiteSpace(fileName))
                    item.Title = fileName;
                item.IsIndeterminate = false;
                item.Progress = 100;
                return;
            }

            var mProg = Regex.Match(line, @"^\[download\]\s+(\d+(?:\.\d+)?)%\s+of\s+~?\s*([^\s]+)\s+at\s+([^\s]+)\s+ETA\s+([^\s]+)");
            if (mProg.Success)
            {
                double pct = double.Parse(mProg.Groups[1].Value, CultureInfo.InvariantCulture);
                item.State = QueueItemState.Downloading;
                item.IsIndeterminate = false;
                item.Progress = pct;
                item.DetailInfo = $"{mProg.Groups[3].Value} • ETA {mProg.Groups[4].Value}";
                return;
            }

            var mDone100 = Regex.Match(line, @"^\[download\]\s+100%\s+of\s+([^\s]+)");
            if (mDone100.Success)
            {
                item.IsIndeterminate = false;
                item.Progress = 100;
                return;
            }

            if (Regex.IsMatch(line, @"^\[(Merger|ExtractAudio|VideoConvertor|EmbedThumbnail|SubtitlesConvertor)\]"))
            {
                item.State = QueueItemState.Processing;
                item.IsIndeterminate = true;
                item.DetailInfo = string.Empty;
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

        private void SetToolActionButtonsEnabled(bool enabled)
        {
            BtnUpdateTools.IsEnabled = enabled;
            BtnAddAndStart.IsEnabled = enabled;
            BtnAddToQueue.IsEnabled = enabled;
            BtnPreviewUrl.IsEnabled = enabled;
            BtnPreviewBatch.IsEnabled = enabled;
        }
    }
}