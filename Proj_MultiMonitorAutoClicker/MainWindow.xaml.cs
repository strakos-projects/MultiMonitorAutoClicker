using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;

namespace MultiMonitorAutoClicker
{
    public partial class MainWindow : Window
    {
        // --- Windows API pro myš ---
        [DllImport("user32.dll")]
        static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll")]
        static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, int dwExtraInfo);
        private const uint MOUSEEVENTF_LEFTDOWN = 0x02;
        private const uint MOUSEEVENTF_LEFTUP = 0x04;

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT p);
        public struct POINT { public int X; public int Y; }

        // --- Windows API pro Hotkeys ---
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int HOTKEY_ID_STARTSTOP = 9000;
        private const int HOTKEY_ID_ADDPOINT = 9001;
        private const uint VK_F8 = 0x77;
        private const uint VK_F7 = 0x76;

        private IntPtr _windowHandle;
        private HwndSource _source;
        private bool _isRunning = false;
        private List<POINT> _points = new List<POINT>();
        private string _iniPath = "settings.ini";

        public MainWindow()
        {
            InitializeComponent();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _windowHandle = new WindowInteropHelper(this).Handle;
            _source = HwndSource.FromHwnd(_windowHandle);
            _source.AddHook(HwndHook);

            // Registrace F8 (Start/Stop) a F7 (Přidat bod pod kurzorem)
            RegisterHotKey(_windowHandle, HOTKEY_ID_STARTSTOP, 0, VK_F8);
            RegisterHotKey(_windowHandle, HOTKEY_ID_ADDPOINT, 0, VK_F7);

            LoadIni();
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_HOTKEY = 0x0312;
            if (msg == WM_HOTKEY)
            {
                if (wParam.ToInt32() == HOTKEY_ID_STARTSTOP)
                {
                    ToggleClicker();
                    handled = true;
                }
                else if (wParam.ToInt32() == HOTKEY_ID_ADDPOINT)
                {
                    AddCurrentMousePosition();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private void AddCurrentMousePosition()
        {
            if (GetCursorPos(out POINT p))
            {
                _points.Add(p);
                LstPoints.Items.Add($"Bod: X={p.X}, Y={p.Y}");
            }
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            _points.Clear();
            LstPoints.Items.Clear();
        }

        private async void ToggleClicker()
        {
            if (_isRunning)
            {
                _isRunning = false;
                TxtStatus.Text = "Stav: ZASTAVENO";
                TxtStatus.Foreground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#E57373"));
            }
            else
            {
                if (_points.Count == 0)
                {
                    MessageBox.Show("Nejprve přidej body pomocí klávesy F7.", "Upozornění", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _isRunning = true;
                TxtStatus.Text = "Stav: BĚŽÍ";
                TxtStatus.Foreground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#81C784"));

                SaveIni();
                await StartClickLoop();
            }
        }

        private async Task StartClickLoop()
        {
            if (!int.TryParse(TxtInterval.Text, out int interval)) interval = 1000;
            if (!int.TryParse(TxtRepeat.Text, out int limit)) limit = 0;

            int cycles = 0;
            while (_isRunning && (limit == 0 || cycles < limit))
            {
                foreach (var point in _points)
                {
                    if (!_isRunning) break;

                    SetCursorPos(point.X, point.Y);
                    mouse_event(MOUSEEVENTF_LEFTDOWN | MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);

                    await Task.Delay(interval);
                }
                cycles++;
            }

            // Auto stop po dosažení limitu
            if (_isRunning)
            {
                _isRunning = false;
                TxtStatus.Text = "Stav: DOKONČENO";
                TxtStatus.Foreground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#E57373"));
            }
        }

        // --- Jednoduchá správa INI souboru ---
        private void SaveIni()
        {
            try
            {
                using (StreamWriter sw = new StreamWriter(_iniPath))
                {
                    sw.WriteLine($"Interval={TxtInterval.Text}");
                    sw.WriteLine($"Limit={TxtRepeat.Text}");
                    foreach (var p in _points)
                    {
                        sw.WriteLine($"Point={p.X},{p.Y}");
                    }
                }
            }
            catch { /* Ignorovat chyby zápisu */ }
        }

        private void LoadIni()
        {
            if (!File.Exists(_iniPath)) return;

            try
            {
                string[] lines = File.ReadAllLines(_iniPath);
                foreach (var line in lines)
                {
                    if (line.StartsWith("Interval=")) TxtInterval.Text = line.Substring(9);
                    else if (line.StartsWith("Limit=")) TxtRepeat.Text = line.Substring(6);
                    else if (line.StartsWith("Point="))
                    {
                        var parts = line.Substring(6).Split(',');
                        if (parts.Length == 2 && int.TryParse(parts[0], out int x) && int.TryParse(parts[1], out int y))
                        {
                            var p = new POINT { X = x, Y = y };
                            _points.Add(p);
                            LstPoints.Items.Add($"Bod: X={p.X}, Y={p.Y}");
                        }
                    }
                }
            }
            catch { /* Ignorovat chyby čtení */ }
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            SaveIni();
            _source.RemoveHook(HwndHook);
            UnregisterHotKey(_windowHandle, HOTKEY_ID_STARTSTOP);
            UnregisterHotKey(_windowHandle, HOTKEY_ID_ADDPOINT);
        }
    }
}