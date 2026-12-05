using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PhoneDisk.Controls;
using PhoneDisk.Services;

namespace PhoneDisk
{
    public class LegendItem
    {
        public Brush Brush { get; set; }
        public string Name { get; set; }
        public string Detail { get; set; }
    }

    public partial class MainWindow : Window
    {
        readonly AdbService _adb = new AdbService();
        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        bool _busy;
        bool _dark = true;
        string _serial;

        public MainWindow()
        {
            InitializeComponent();
            ShowDemo();
            _timer.Tick += async (s, e) => await RefreshDevice(false);
            Loaded += async (s, e) => { await RefreshDevice(true); _timer.Start(); };
        }

        // ---------- Навигация и тема ----------

        void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (PageHome == null) return;
            string tag = (string)((RadioButton)sender).Tag;
            if (tag == "home")
            {
                PageHome.Visibility = Visibility.Visible;
                PagePlaceholder.Visibility = Visibility.Collapsed;
                return;
            }
            PageHome.Visibility = Visibility.Collapsed;
            PagePlaceholder.Visibility = Visibility.Visible;
            string title = ((RadioButton)sender).Content.ToString();
            PlaceholderTitle.Text = title;
            PlaceholderText.Text = "Этот раздел появится на следующих этапах разработки";
        }

        void Theme_Click(object sender, RoutedEventArgs e)
        {
            _dark = !_dark;
            Application.Current.Resources.MergedDictionaries[0] = new ResourceDictionary
            {
                Source = new Uri(_dark ? "Themes/Dark.xaml" : "Themes/Light.xaml", UriKind.Relative)
            };
            Chart.InvalidateVisual();
        }

        // ---------- Подключение телефона ----------

        void SetStatus(string text, Color color)
        {
            StatusText.Text = text;
            StatusDot.Fill = new SolidColorBrush(color);
        }

        async Task RefreshDevice(bool force)
        {
            if (_busy) return;
            _busy = true;
            try
            {
                if (!_adb.IsAvailable)
                {
                    SetStatus("Не найден файл adb\\adb.exe рядом с программой. Переустановите программу или скачайте сборку заново.", Colors.OrangeRed);
                    return;
                }

                var devices = await Task.Run(() => _adb.GetDevices());
                if (devices.Count == 0)
                {
                    if (_serial != null || force) ShowDemo();
                    _serial = null;
                    DeviceName.Text = "Телефон не подключён";
                    AndroidText.Text = "";
                    BtnRepeat.IsEnabled = false;
                    SetStatus("Телефон не найден. Подключите его USB-кабелем и включите «Отладку по USB» (Настройки → Для разработчиков). Кабель должен передавать данные, а не только заряжать.", Colors.Orange);
                    return;
                }

                var d = devices[0];
                if (d.State == "unauthorized")
                {
                    SetStatus("Телефон подключён, но не разрешил доступ. Посмотрите на экран телефона и нажмите «Разрешить» в окне «Разрешить отладку по USB?».", Colors.Orange);
                    return;
                }
                if (d.State != "device")
                {
                    SetStatus("Телефон в состоянии «" + d.State + "». Переподключите кабель.", Colors.Orange);
                    return;
                }

                if (force || _serial != d.Serial)
                {
                    _serial = d.Serial;
                    await LoadDevice(d.Serial);
                }
            }
            finally
            {
                _busy = false;
            }
        }

        async Task LoadDevice(string serial)
        {
            SetStatus("Читаю данные телефона…", Colors.Gray);
            var info = await Task.Run(() => _adb.GetInfo(serial));
            var st = await Task.Run(() => _adb.GetStorage(serial));

            string name = (info.Manufacturer + " " + info.Model).Trim();
            DeviceName.Text = name.Length > 0 ? name : "Android-устройство";
            AndroidText.Text = "Android " + info.AndroidVersion;
            BtnRepeat.IsEnabled = true;

            if (!st.Ok)
            {
                SetStatus("Телефон подключён, но объём памяти прочитать не удалось.", Colors.Orange);
                return;
            }
            SetStatus("Подключено по USB (ADB). Данные о памяти получены.", Colors.LimeGreen);
            ShowStorage(st, false);
            LastScanText.Text = "Последнее сканирование: " + DateTime.Now.ToString("dd.MM.yyyy HH:mm");
        }

        async void Analyze_Click(object sender, RoutedEventArgs e)
        {
            if (_serial == null)
            {
                MessageBox.Show("Сначала подключите телефон по USB.", "PhoneDisk", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            await LoadDevice(_serial);
            MessageBox.Show("Сейчас показан общий объём памяти. Подробное сканирование файлов и папок будет добавлено на следующем этапе.",
                "PhoneDisk", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // ---------- Отображение ----------

        static string Size(long bytes)
        {
            double gb = bytes / 1e9;
            if (gb >= 1) return gb.ToString("0.0") + " ГБ";
            return (bytes / 1e6).ToString("0") + " МБ";
        }

        void ShowStorage(StorageInfo st, bool demo)
        {
            DemoBadge.Visibility = demo ? Visibility.Visible : Visibility.Collapsed;
            TotalText.Text = Size(st.Total);
            UsedText.Text = Size(st.Used);
            FreeText.Text = Size(st.Free);
            double pct = st.Total > 0 ? 100.0 * st.Used / st.Total : 0;
            CenterPercent.Text = pct.ToString("0") + "%";

            var accent = (Color)ColorConverter.ConvertFromString("#7C6CFF");
            var gray = (Color)ColorConverter.ConvertFromString("#949BAA");
            Chart.Segments = new List<ChartSegment>
            {
                new ChartSegment { Name = "Занято", Value = st.Used, Color = accent },
                new ChartSegment { Name = "Свободно", Value = st.Free, Color = gray }
            };
            Legend.ItemsSource = new List<LegendItem>
            {
                new LegendItem { Brush = new SolidColorBrush(accent), Name = "Занято", Detail = Size(st.Used) },
                new LegendItem { Brush = new SolidColorBrush(gray), Name = "Свободно", Detail = Size(st.Free) }
            };
        }

        void ShowDemo()
        {
            DemoBadge.Visibility = Visibility.Visible;
            long G = 1000000000L;
            var items = new[]
            {
                Tuple.Create("Видео", 41L, "#FF7A59"),
                Tuple.Create("Приложения", 38L, "#7C6CFF"),
                Tuple.Create("Фотографии", 24L, "#2EC4B6"),
                Tuple.Create("Прочее", 15L, "#F5C542"),
                Tuple.Create("Музыка", 6L, "#E65FA5"),
                Tuple.Create("Документы", 3L, "#5AA9FF"),
            };
            var segs = new List<ChartSegment>();
            var legend = new List<LegendItem>();
            long used = 0;
            foreach (var it in items)
            {
                var col = (Color)ColorConverter.ConvertFromString(it.Item3);
                segs.Add(new ChartSegment { Name = it.Item1, Value = it.Item2, Color = col });
                legend.Add(new LegendItem { Brush = new SolidColorBrush(col), Name = it.Item1, Detail = Size(it.Item2 * G) });
                used += it.Item2;
            }
            long total = 256, free = total - used;
            var gray = (Color)ColorConverter.ConvertFromString("#949BAA");
            segs.Add(new ChartSegment { Name = "Свободно", Value = free, Color = gray });
            legend.Add(new LegendItem { Brush = new SolidColorBrush(gray), Name = "Свободно", Detail = Size(free * G) });

            TotalText.Text = Size(total * G);
            UsedText.Text = Size(used * G);
            FreeText.Text = Size(free * G);
            CenterPercent.Text = (100.0 * used / total).ToString("0") + "%";
            Chart.Segments = segs;
            Legend.ItemsSource = legend;
        }
    }
}
