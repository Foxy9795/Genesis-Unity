using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        long owner;
        if (args.Length < 2 || !long.TryParse(args[0], out owner) || !CampaignWindow.IsWindow(new IntPtr(owner)))
            return 2;
        try
        {
            CampaignWindow.MatchParentDpi(new IntPtr(owner));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool fullscreen = args.Length > 2 && args[2] == "1";
            var port = 0;
            if (args.Length > 3) int.TryParse(args[3], out port);
            Application.Run(new CampaignWindow(new IntPtr(owner), args[1], fullscreen, port));
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(args[1], error.GetBaseException().Message);
            return 1;
        }
    }
}

internal sealed class CampaignWindow : Form
{
    private const string Origin = "https://campaign.genesis.local";
    private readonly IntPtr unity;
    private readonly string errorFile;
    private readonly int testPort;
    private readonly WebView2 view = new WebView2();
    private readonly Label status = new Label();
    private bool fullscreen;
    private readonly Timer resize = new Timer { Interval = 100 };

    internal CampaignWindow(IntPtr owner, string path, bool isFullscreen, int port)
    {
        unity = owner;
        errorFile = path;
        testPort = port;
        fullscreen = isFullscreen;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.FromArgb(17, 23, 33);
        Text = "Complete Campaign";
        status.Text = "Loading Complete Campaign…";
        status.TextAlign = ContentAlignment.MiddleCenter;
        status.ForeColor = Color.White;
        status.BackColor = BackColor;
        status.Dock = DockStyle.Fill;
        view.Dock = DockStyle.Fill;
        view.DefaultBackgroundColor = BackColor;
        Controls.Add(view);
        Controls.Add(status);
        status.BringToFront();
        Shown += OnShown;
        resize.Tick += delegate { Fit(); };
    }

    private async void OnShown(object sender, EventArgs args)
    {
        try
        {
            const int ChildStyle = 0x56000000; // WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN | WS_CLIPSIBLINGS
            SetWindowLongPtr(Handle, -16, new IntPtr(ChildStyle));
            SetLastError(0);
            if (SetParent(Handle, unity) == IntPtr.Zero && Marshal.GetLastWin32Error() != 0)
                throw new InvalidOperationException("The complete campaign could not attach to the Unity window.");
            Fit(true);
            resize.Start();

            string content = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Game");
            if (!File.Exists(Path.Combine(content, "index.html")))
                throw new FileNotFoundException("The bundled campaign files are missing.");
            string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Genesis", "CompleteCampaign");
            bool testing = testPort > 1024 && testPort <= 65535;
            string options = testing ? "--remote-debugging-port=" + testPort : null;
            if (testing) profile = Path.Combine(profile, "Smoke-" + testPort);
            var environment = await CoreWebView2Environment.CreateAsync(null, profile, new CoreWebView2EnvironmentOptions(options));
            if (IsDisposed) return;
            await view.EnsureCoreWebView2Async(environment);
            if (IsDisposed) return;
            var browser = view.CoreWebView2;
            browser.Settings.AreDefaultContextMenusEnabled = false;
            browser.Settings.AreBrowserAcceleratorKeysEnabled = false;
            browser.Settings.AreDevToolsEnabled = testing;
            browser.Settings.IsStatusBarEnabled = false;
            browser.Settings.AreHostObjectsAllowed = false;
            browser.NavigationStarting += delegate(object source, CoreWebView2NavigationStartingEventArgs eventArgs)
            {
                if (!IsCampaignUri(eventArgs.Uri)) eventArgs.Cancel = true;
            };
            browser.NewWindowRequested += delegate(object source, CoreWebView2NewWindowRequestedEventArgs eventArgs)
            {
                eventArgs.Handled = true;
            };
            browser.Settings.IsWebMessageEnabled = true;
            browser.WebMessageReceived += delegate(object source, CoreWebView2WebMessageReceivedEventArgs request)
            {
                if (!IsCampaignUri(request.Source)) return;
                string command;
                try { command = request.TryGetWebMessageAsString(); }
                catch (ArgumentException) { return; }
                if (command == "genesis:return")
                {
                    Close();
                    return;
                }
                if (command == "genesis:fullscreen:state")
                {
                    browser.PostWebMessageAsString(fullscreen ? "genesis:fullscreen:1" : "genesis:fullscreen:0");
                    return;
                }
                if (command != "genesis:fullscreen:1" && command != "genesis:fullscreen:0") return;
                bool requested = command == "genesis:fullscreen:1";
                try
                {
                    WriteFullscreenSignal(requested);
                    fullscreen = requested;
                    browser.PostWebMessageAsString(command);
                }
                catch (IOException) { browser.PostWebMessageAsString("genesis:fullscreen:error"); }
                catch (UnauthorizedAccessException) { browser.PostWebMessageAsString("genesis:fullscreen:error"); }
            };
            browser.NavigationCompleted += delegate(object source, CoreWebView2NavigationCompletedEventArgs eventArgs)
            {
                if (eventArgs.IsSuccess) status.Hide();
                else ShowError("The local campaign could not load (" + eventArgs.WebErrorStatus + ").");
            };
            browser.SetVirtualHostNameToFolderMapping("campaign.genesis.local", content, CoreWebView2HostResourceAccessKind.DenyCors);
            browser.Navigate(Origin + "/index.html?campaign=1");
            view.Focus();
        }
        catch (Exception error)
        {
            if (!IsDisposed) ShowError(error.GetBaseException().Message);
        }
    }

    private void WriteFullscreenSignal(bool fullscreen)
    {
        string signal = errorFile + ".fullscreen", staged = signal + ".tmp";
        File.WriteAllText(staged, fullscreen ? "1" : "0");
        if (File.Exists(signal)) File.Replace(staged, signal, null);
        else File.Move(staged, signal);
    }

    private static bool IsCampaignUri(string value)
    {
        Uri url;
        return Uri.TryCreate(value, UriKind.Absolute, out url) &&
            url.Scheme == Uri.UriSchemeHttps && url.Host == "campaign.genesis.local" && url.IsDefaultPort;
    }

    private void ShowError(string detail)
    {
        File.WriteAllText(errorFile, detail);
        view.Hide();
        status.Text = detail + "\r\n\r\nThe complete campaign requires the Microsoft Edge WebView2 Runtime.";
        status.Show();
        var back = new Button { Text = "Return to Unity", Dock = DockStyle.Bottom, Height = 48 };
        back.Click += delegate { Close(); };
        Controls.Add(back);
        back.BringToFront();
    }

    private void Fit(bool attaching = false)
    {
        Rect bounds, current;
        var origin = new Point();

        if (!IsWindow(unity) || !GetClientRect(unity, out bounds))
        {
            Close();
            return;
        }
        if (bounds.Right <= 0 || bounds.Bottom <= 0) return;
        const uint NoActivate = 0x0010, NoZOrder = 0x0004, FrameChanged = 0x0020, ShowWindow = 0x0040;
        if (attaching)
        {
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, bounds.Right, bounds.Bottom, NoActivate | FrameChanged | ShowWindow);
        }
        else if (ClientToScreen(unity, ref origin) && GetWindowRect(Handle, out current) &&
            (current.Left != origin.X || current.Top != origin.Y ||
             current.Right - current.Left != bounds.Right || current.Bottom - current.Top != bounds.Bottom))
        {
            SetWindowPos(Handle, IntPtr.Zero, 0, 0, bounds.Right, bounds.Bottom, NoActivate | NoZOrder);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) resize.Dispose();
        base.Dispose(disposing);
    }

    internal static void MatchParentDpi(IntPtr parent)
    {
        try
        {
            var context = GetWindowDpiAwarenessContext(parent);
            if (context != IntPtr.Zero) SetThreadDpiAwarenessContext(context);
        }
        catch (EntryPointNotFoundException) { }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool GetClientRect(IntPtr hwnd, out Rect bounds);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr style);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after,
        int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect bounds);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hwnd, ref Point point);
    [DllImport("user32.dll")] private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("kernel32.dll")] private static extern void SetLastError(uint value);
}
