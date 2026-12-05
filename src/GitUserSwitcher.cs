// Git User Switcher – switch between Git identities (GitHub, GitLab, Bitbucket, Azure DevOps, self-hosted).
// WPF without the XAML compiler: the UI (MainWindow.xaml) is embedded and loaded at runtime.
// Build with build.cmd (uses the C# compiler that ships with Windows / .NET Framework 4.x, C# 5).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

[assembly: AssemblyTitle("Git User Switcher")]
[assembly: AssemblyProduct("Git User Switcher")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace GitUserSwitcher
{
    // ------------------------------------------------------------------ Data

    [DataContract]
    public class Profile
    {
        [DataMember(Order = 1)] public string Label { get; set; }
        // Only used to read profiles from the first version (GitHub only)
        [DataMember(Order = 2, EmitDefaultValue = false)] public string GitHubLogin { get; set; }
        [DataMember(Order = 3)] public string Name { get; set; }
        [DataMember(Order = 4)] public string Email { get; set; }
        [DataMember(Order = 5)] public string Host { get; set; }
        [DataMember(Order = 6)] public string Username { get; set; }

        public string DisplayLabel
        {
            get { return string.IsNullOrWhiteSpace(Label) ? Username : Label; }
        }

        public string Key
        {
            get { return ((Host ?? "") + "|" + (Username ?? "")).ToLowerInvariant(); }
        }
    }

    public static class ProfileStore
    {
        // GUS_DATA_DIR overrides the data folder (handy for testing without touching real profiles)
        public static readonly string Folder =
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GUS_DATA_DIR"))
                ? Environment.GetEnvironmentVariable("GUS_DATA_DIR")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GitUserSwitcher");
        public static readonly string FilePath = Path.Combine(Folder, "profiles.json");

        public static List<Profile> Load()
        {
            if (!File.Exists(FilePath)) return new List<Profile>();
            List<Profile> list;
            using (var fs = File.OpenRead(FilePath))
                list = new DataContractJsonSerializer(typeof(List<Profile>)).ReadObject(fs) as List<Profile>;
            list = list ?? new List<Profile>();

            bool migrated = false;
            foreach (var p in list)
            {
                if (string.IsNullOrEmpty(p.Username) && !string.IsNullOrEmpty(p.GitHubLogin))
                {
                    p.Username = p.GitHubLogin;
                    p.Host = "github.com";
                    migrated = true;
                }
                if (p.GitHubLogin != null) { p.GitHubLogin = null; migrated = true; }
                if (string.IsNullOrEmpty(p.Host)) { p.Host = "github.com"; migrated = true; }
            }
            if (migrated) Save(list);
            return list;
        }

        public static void Save(List<Profile> profiles)
        {
            Directory.CreateDirectory(Folder);
            var tmp = FilePath + ".tmp";
            using (var fs = File.Create(tmp))
                new DataContractJsonSerializer(typeof(List<Profile>)).WriteObject(fs, profiles);
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
            else File.Move(tmp, FilePath);
        }
    }

    // ------------------------------------------------------------------ Git

    public class GitResult
    {
        public int ExitCode;
        public string Output = "";
        public string Error = "";
        public bool Ok { get { return ExitCode == 0; } }
    }

    public static class Git
    {
        public static GitResult Run(string[] args, string stdin = null, IDictionary<string, string> env = null, int timeoutMs = 30000)
        {
            var psi = new ProcessStartInfo("git", string.Join(" ", args.Select(Quote)));
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.RedirectStandardInput = stdin != null;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            if (env != null) foreach (var kv in env) psi.EnvironmentVariables[kv.Key] = kv.Value;

            using (var p = Process.Start(psi))
            {
                var outTask = p.StandardOutput.ReadToEndAsync();
                var errTask = p.StandardError.ReadToEndAsync();
                if (stdin != null)
                {
                    var bytes = new UTF8Encoding(false).GetBytes(stdin);
                    p.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                    p.StandardInput.Close();
                }
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    return new GitResult { ExitCode = -1, Error = L.T("err.timeout") };
                }
                p.WaitForExit();
                return new GitResult { ExitCode = p.ExitCode, Output = outTask.Result.Trim(), Error = errTask.Result.Trim() };
            }
        }

        public static GitResult Run(params string[] args) { return Run(args, null, null, 30000); }

        // Windows command-line quoting (CommandLineToArgvW rules)
        static string Quote(string arg)
        {
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            var sb = new StringBuilder("\"");
            int backslashes = 0;
            foreach (var c in arg)
            {
                if (c == '\\') { backslashes++; continue; }
                if (c == '"') sb.Append('\\', backslashes * 2 + 1);
                else sb.Append('\\', backslashes);
                backslashes = 0;
                sb.Append(c);
            }
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        public static string CredUserKey(string host) { return "credential.https://" + host + ".username"; }

        public static string GetGlobal(string key)
        {
            var r = Run("config", "--global", "--get", key);
            return r.Ok ? r.Output : "";
        }

        public static void SetGlobal(string key, string value)
        {
            var r = Run("config", "--global", key, value);
            if (!r.Ok) throw new Exception(L.F("err.gitConfig", key, r.Error));
        }

        static string CredInput(Profile p)
        {
            return "protocol=https\nhost=" + p.Host + "\nusername=" + p.Username + "\n\n";
        }

        static Dictionary<string, string> NoPrompt()
        {
            return new Dictionary<string, string>
            {
                { "GIT_TERMINAL_PROMPT", "0" }, { "GCM_INTERACTIVE", "never" }, { "GCM_GUI_PROMPT", "false" },
                // keeps GCM from writing "credential.<host>.provider" to the global config during the silent check
                { "GCM_AUTODETECT_TIMEOUT", "0" }
            };
        }

        // Asks the credential helper (e.g. Git Credential Manager) whether a login is stored – without prompting.
        public static bool HasStoredLogin(Profile p)
        {
            var r = Run(new[] { "credential", "fill" }, CredInput(p), NoPrompt(), 15000);
            return r.Ok && r.Output.Split('\n').Any(l => l.StartsWith("password="));
        }

        // Signs in through the credential helper (opens its sign-in UI) and stores the result.
        public static GitResult Login(Profile p, bool force)
        {
            var env = new Dictionary<string, string> { { "GIT_TERMINAL_PROMPT", "0" } };
            if (force) Run(new[] { "credential", "reject" }, CredInput(p), env, 15000);
            var fill = Run(new[] { "credential", "fill" }, CredInput(p), env, 10 * 60 * 1000);
            if (!fill.Ok || !fill.Output.Contains("password="))
                return new GitResult { ExitCode = fill.Ok ? 1 : fill.ExitCode, Error = fill.Error };
            var approve = Run(new[] { "credential", "approve" }, fill.Output + "\n\n", env, 30000);
            return new GitResult { ExitCode = approve.ExitCode, Error = approve.Error };
        }

        public static GitResult Logout(Profile p)
        {
            return Run(new[] { "credential", "reject" }, CredInput(p), NoPrompt(), 15000);
        }
    }

    // ------------------------------------------------------------------ View model

    public class ProfileItem
    {
        public Profile Profile { get; set; }
        public string Initials { get; set; }
        public string Title { get; set; }
        public string Identity { get; set; }
        public string Host { get; set; }
        public string UserTag { get; set; }
        public string LoginText { get; set; }
        public bool HasLogin { get; set; }
        public bool IsActive { get; set; }
    }

    class Snapshot
    {
        public List<Profile> Profiles;
        public string Name, Email;
        public Dictionary<string, string> CredUsers;
        public string LoadError;
    }

    // ------------------------------------------------------------------ Window

    class MainController
    {
        readonly Window win;
        readonly Settings settings;
        readonly ItemsControl list;
        readonly FrameworkElement emptyState, overlay, formPanel, busyBar;
        readonly Run heroName, heroCursor;
        readonly TextBlock heroLead, status, pathText, dlgKicker, dlgTitle, dlgText, dlgError;
        readonly WrapPanel heroTags;
        readonly StackPanel dlgButtons;
        readonly TextBox fLabel, fHost, fUser, fName, fEmail;
        readonly TranslateTransform dialogShift, busyShift;
        readonly Button btnMax, btnLangDe, btnLangEn;

        Snapshot snap = new Snapshot { Profiles = new List<Profile>(), CredUsers = new Dictionary<string, string>() };
        readonly Dictionary<string, bool> loginStates = new Dictionary<string, bool>();
        int refreshToken;

        TaskCompletionSource<string> dlgTcs;
        Func<string, bool> dlgValidate;
        string dlgCancelId, dlgDefaultId;

        static readonly SolidColorBrush PinkLight = Brush("#e0559a");
        static readonly SolidColorBrush PinkSoft = Brush("#2Ec12872");
        static readonly SolidColorBrush Muted = Brush("#B3FFFFFF");
        static readonly SolidColorBrush Line = Brush("#33FFFFFF");

        static SolidColorBrush Brush(string hex) { return (SolidColorBrush)new BrushConverter().ConvertFromString(hex); }

        T F<T>(string name) where T : class { return (T)win.FindName(name); }

        public MainController(Window w, Settings s)
        {
            win = w;
            settings = s;
            list = F<ItemsControl>("list");
            emptyState = F<FrameworkElement>("emptyState");
            overlay = F<FrameworkElement>("overlay");
            formPanel = F<FrameworkElement>("formPanel");
            busyBar = F<FrameworkElement>("busyBar");
            heroName = F<Run>("heroName");
            heroCursor = F<Run>("heroCursor");
            heroLead = F<TextBlock>("heroLead");
            heroTags = F<WrapPanel>("heroTags");
            status = F<TextBlock>("status");
            pathText = F<TextBlock>("pathText");
            dlgKicker = F<TextBlock>("dlgKicker");
            dlgTitle = F<TextBlock>("dlgTitle");
            dlgText = F<TextBlock>("dlgText");
            dlgError = F<TextBlock>("dlgError");
            dlgButtons = F<StackPanel>("dlgButtons");
            fLabel = F<TextBox>("fLabel");
            fHost = F<TextBox>("fHost");
            fUser = F<TextBox>("fUser");
            fName = F<TextBox>("fName");
            fEmail = F<TextBox>("fEmail");
            dialogShift = F<TranslateTransform>("dialogShift");
            busyShift = F<TranslateTransform>("busyShift");
            btnMax = F<Button>("btnMax");
            btnLangDe = F<Button>("btnLangDe");
            btnLangEn = F<Button>("btnLangEn");

            SetupWindowChrome();
            ApplyLanguage(L.Lang, false);
            btnLangDe.Click += delegate { ApplyLanguage("de", true); };
            btnLangEn.Click += delegate { ApplyLanguage("en", true); };

            // Blinking cursor after the name
            var cursorBrush = new SolidColorBrush(Color.FromRgb(0xc1, 0x28, 0x72));
            heroCursor.Foreground = cursorBrush;
            var blink = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(1.1), RepeatBehavior = RepeatBehavior.Forever };
            blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.55))));
            cursorBrush.BeginAnimation(System.Windows.Media.Brush.OpacityProperty, blink);

            pathText.Text = ProfileStore.FilePath.Replace(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "%APPDATA%");

            F<Button>("btnAdd").Click += delegate { AddProfile(); };
            F<Button>("btnRefresh").Click += delegate { Refresh(L.T("status.refreshed")); };
            list.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnCardButton));
            F<WrapPanel>("hostChips").AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(delegate (object sender, RoutedEventArgs e)
            {
                var b = e.OriginalSource as Button;
                if (b != null) { fHost.Text = (string)b.Content; fUser.Focus(); }
            }));
            win.PreviewKeyDown += OnKey;
            win.Loaded += delegate { Refresh(null); };
        }

        void ApplyLanguage(string lang, bool user)
        {
            L.Lang = lang;
            L.ApplyTo(win.Resources);
            btnLangDe.Tag = lang == "de" ? "on" : null;
            btnLangEn.Tag = lang == "en" ? "on" : null;
            win.Language = XmlLanguage.GetLanguage(lang == "de" ? "de-DE" : "en-US");
            if (!user) return;
            settings.Language = lang;
            settings.Save();
            Render();
            SetStatus(L.T("status.lang"));
        }

        // ---------------------------------------------------------- Window chrome

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        void SetupWindowChrome()
        {
            var chrome = new WindowChrome
            {
                CaptionHeight = 44,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            };
            WindowChrome.SetWindowChrome(win, chrome);
            foreach (var n in new[] { "btnMin", "btnMax", "btnClose", "btnLangDe", "btnLangEn" })
                WindowChrome.SetIsHitTestVisibleInChrome(F<Button>(n), true);

            F<Button>("btnMin").Click += delegate { win.WindowState = WindowState.Minimized; };
            btnMax.Click += delegate { win.WindowState = win.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; };
            F<Button>("btnClose").Click += delegate { win.Close(); };
            win.StateChanged += delegate
            {
                bool max = win.WindowState == WindowState.Maximized;
                btnMax.Content = max ? "" : "";
                F<Grid>("root").Margin = max ? new Thickness(7) : new Thickness(0);
            };

            win.SourceInitialized += delegate
            {
                var hwnd = new WindowInteropHelper(win).Handle;
                int dark = 1, round = 2, border = 0x001f1f1f; // COLORREF = 0x00BBGGRR
                try
                {
                    DwmSetWindowAttribute(hwnd, 20, ref dark, 4);   // DWMWA_USE_IMMERSIVE_DARK_MODE
                    DwmSetWindowAttribute(hwnd, 33, ref round, 4);  // DWMWA_WINDOW_CORNER_PREFERENCE
                    DwmSetWindowAttribute(hwnd, 34, ref border, 4); // DWMWA_BORDER_COLOR
                }
                catch { }
            };
        }

        // ---------------------------------------------------------- Load & render

        static Snapshot ReadState()
        {
            var s = new Snapshot { CredUsers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) };
            try { s.Profiles = ProfileStore.Load(); }
            catch (Exception ex) { s.Profiles = new List<Profile>(); s.LoadError = ex.Message; }
            s.Name = Git.GetGlobal("user.name");
            s.Email = Git.GetGlobal("user.email");
            foreach (var host in s.Profiles.Select(p => p.Host).Distinct(StringComparer.OrdinalIgnoreCase))
                s.CredUsers[host] = Git.GetGlobal(Git.CredUserKey(host));
            return s;
        }

        async void Refresh(string message)
        {
            int token = ++refreshToken;
            if (message != null) SetStatus(message);
            var s = await Task.Run(() => ReadState());
            if (token != refreshToken) return;
            snap = s;
            if (s.LoadError != null) await Error(L.T("loadFailed"), s.LoadError);
            Render();

            var profiles = s.Profiles.ToList();
            var results = await Task.WhenAll(profiles.Select(p => Task.Run(() => Git.HasStoredLogin(p))));
            if (token != refreshToken) return;
            for (int i = 0; i < profiles.Count; i++) loginStates[profiles[i].Key] = results[i];
            Render();
        }

        static bool Eq(string a, string b)
        {
            return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        bool IsActive(Profile p)
        {
            string cred;
            snap.CredUsers.TryGetValue(p.Host, out cred);
            return Eq(p.Name, snap.Name) && Eq(p.Email, snap.Email) && Eq(p.Username, cred);
        }

        static string Initials(string text)
        {
            var parts = (text ?? "").Split(new[] { ' ', '-', '_', '.', '@' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) return (parts[0].Substring(0, 1) + parts[1].Substring(0, 1)).ToUpperInvariant();
            if (parts.Length == 1) return parts[0].Substring(0, Math.Min(2, parts[0].Length)).ToUpperInvariant();
            return "?";
        }

        void Render()
        {
            var items = new List<ProfileItem>();
            Profile active = null;
            foreach (var p in snap.Profiles)
            {
                bool login;
                bool known = loginStates.TryGetValue(p.Key, out login);
                bool isActive = IsActive(p);
                if (isActive && active == null) active = p;
                items.Add(new ProfileItem
                {
                    Profile = p,
                    Initials = Initials(p.DisplayLabel),
                    Title = p.DisplayLabel,
                    Identity = p.Name + "  <" + p.Email + ">",
                    Host = p.Host,
                    UserTag = "@" + p.Username,
                    LoginText = L.T(!known ? "login.checking" : login ? "login.stored" : "login.none"),
                    HasLogin = known && login,
                    IsActive = isActive
                });
            }
            list.ItemsSource = items;
            emptyState.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // Hero
            heroTags.Children.Clear();
            if (active != null)
            {
                heroName.Text = active.DisplayLabel;
                heroLead.Text = active.Name + "  <" + active.Email + ">";
            }
            else if (!string.IsNullOrEmpty(snap.Name) || !string.IsNullOrEmpty(snap.Email))
            {
                heroName.Text = string.IsNullOrEmpty(snap.Name) ? L.T("hero.unknown") : snap.Name;
                heroLead.Text = (string.IsNullOrEmpty(snap.Name) ? L.T("hero.noName") : snap.Name) + "  <" +
                                (string.IsNullOrEmpty(snap.Email) ? L.T("hero.noEmail") : snap.Email) + ">";
                if (snap.Profiles.Count > 0) heroTags.Children.Add(MakeTag(L.T("hero.noMatch"), false));
            }
            else
            {
                heroName.Text = L.T("hero.none");
                heroLead.Text = L.T("hero.notSet");
            }
            foreach (var kv in snap.CredUsers.Where(k => !string.IsNullOrEmpty(k.Value)).OrderBy(k => k.Key))
            {
                bool hl = active != null && Eq(active.Host, kv.Key);
                heroTags.Children.Add(MakeTag(kv.Key + " → @" + kv.Value, hl));
            }
        }

        static Border MakeTag(string text, bool pink)
        {
            return new Border
            {
                Child = new TextBlock { Text = text, FontSize = 12, Foreground = pink ? PinkLight : Muted },
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(10, 2, 10, 3),
                Margin = new Thickness(0, 0, 8, 6),
                BorderThickness = new Thickness(1),
                BorderBrush = pink ? Brushes.Transparent : Line,
                Background = pink ? PinkSoft : Brushes.Transparent
            };
        }

        void SetStatus(string text)
        {
            status.Text = text ?? "";
            status.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)));
        }

        // ---------------------------------------------------------- Actions

        void OnCardButton(object sender, RoutedEventArgs e)
        {
            var b = e.OriginalSource as Button;
            if (b == null) return;
            var item = b.DataContext as ProfileItem;
            if (item == null) return;
            switch (b.Tag as string)
            {
                case "activate": Activate(item.Profile); break;
                case "login": Login(item.Profile); break;
                case "edit": EditProfile(item.Profile); break;
                case "delete": DeleteProfile(item.Profile); break;
            }
        }

        static void Apply(Profile p)
        {
            Git.SetGlobal("user.name", p.Name);
            Git.SetGlobal("user.email", p.Email);
            Git.SetGlobal(Git.CredUserKey(p.Host), p.Username);
        }

        async void Activate(Profile p)
        {
            string error = null;
            try { await Task.Run(() => Apply(p)); }
            catch (Exception ex) { error = ex.Message; }
            if (error != null)
            {
                await Error(L.T("activateFailed"), error);
                return;
            }
            Refresh(L.F("status.active", p.DisplayLabel, p.Host));

            bool login;
            if (loginStates.TryGetValue(p.Key, out login) && !login)
            {
                var r = await Ask(L.T("k.login"), L.F("activated.title", p.DisplayLabel),
                    L.F("activated.noLogin", p.Username, p.Host), false, "later", null,
                    new[] { "later", L.T("later"), "GhostButton" }, new[] { "login", L.T("signInNow"), "PillButton" });
                if (r == "login") Login(p);
            }
        }

        async void AddProfile()
        {
            var p = await ShowForm(null);
            if (p == null) return;
            snap.Profiles.Add(p);
            if (await SaveProfiles()) Refresh(L.F("status.added", p.DisplayLabel));
        }

        async void EditProfile(Profile old)
        {
            bool wasActive = IsActive(old);
            var p = await ShowForm(old);
            if (p == null) return;
            int idx = snap.Profiles.IndexOf(old);
            if (idx < 0) return;
            snap.Profiles[idx] = p;
            if (!await SaveProfiles()) return;
            if (wasActive)
            {
                string error = null;
                try { await Task.Run(() => Apply(p)); }
                catch (Exception ex) { error = ex.Message; }
                if (error != null) SetStatus(L.F("status.error", error));
            }
            Refresh(L.F("status.saved", p.DisplayLabel) + (wasActive ? L.T("status.reapplied") : ""));
        }

        async void DeleteProfile(Profile p)
        {
            bool login;
            bool hasLogin = loginStates.TryGetValue(p.Key, out login) && login;
            string r;
            if (hasLogin)
                r = await Ask(L.T("k.delete"), L.F("delete.title", p.DisplayLabel),
                    L.T("delete.text") + "\n\n" + L.F("delete.alsoLogin", p.Username, p.Host),
                    false, "cancel", null,
                    new[] { "cancel", L.T("cancel"), "GhostButton" },
                    new[] { "profile", L.T("delete.profileOnly"), "GhostButton" },
                    new[] { "all", L.T("delete.all"), "PillButton" });
            else
                r = await Ask(L.T("k.delete"), L.F("delete.title", p.DisplayLabel), L.T("delete.text"), false, "cancel", null,
                    new[] { "cancel", L.T("cancel"), "GhostButton" }, new[] { "profile", L.T("delete.btn"), "PillButton" });
            if (r == "cancel") return;

            if (r == "all")
            {
                var res = await Task.Run(() => Git.Logout(p));
                if (!res.Ok) SetStatus(L.F("status.logoutFailed", res.Error));
                loginStates.Remove(p.Key);
            }
            snap.Profiles.Remove(p);
            if (await SaveProfiles()) Refresh(L.F("status.deleted", p.DisplayLabel));
        }

        async void Login(Profile p)
        {
            bool login, force = false;
            if (loginStates.TryGetValue(p.Key, out login) && login)
            {
                var c = await Ask(L.T("k.login"), L.T("relogin.title"), L.F("relogin.text", p.Username, p.Host),
                    false, "cancel", null,
                    new[] { "cancel", L.T("cancel"), "GhostButton" }, new[] { "ok", L.T("relogin.btn"), "PillButton" });
                if (c != "ok") return;
                force = true;
            }

            ShowBusy(L.T("k.login"), L.F("busy.title", p.Host), L.F("busy.text", p.Username));
            var result = await Task.Run(() => Git.Login(p, force));
            HideOverlay();

            if (result.Ok)
            {
                loginStates[p.Key] = true;
                Refresh(L.F("status.loginStored", p.Username, p.Host));
            }
            else
            {
                await Ask(L.T("k.login"), L.T("login.incomplete"),
                    string.IsNullOrEmpty(result.Error) ? L.T("login.aborted") : result.Error,
                    false, "ok", null, new[] { "ok", L.T("ok"), "PillButton" });
                Refresh(null);
            }
        }

        async Task<bool> SaveProfiles()
        {
            string error = null;
            try { ProfileStore.Save(snap.Profiles); }
            catch (Exception ex) { error = ex.Message; }
            if (error == null) return true;
            await Error(L.T("saveFailed"), error);
            return false;
        }

        Task<string> Error(string title, string text)
        {
            return Ask(L.T("k.error"), title, text, false, "ok", null, new[] { "ok", L.T("ok"), "PillButton" });
        }

        // ---------------------------------------------------------- Form

        static string NormalizeHost(string input)
        {
            var h = (input ?? "").Trim();
            int scheme = h.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0) h = h.Substring(scheme + 3);
            int at = h.IndexOf('@');
            int slash = h.IndexOf('/');
            if (at >= 0 && (slash < 0 || at < slash)) h = h.Substring(at + 1);
            slash = h.IndexOf('/');
            if (slash >= 0) h = h.Substring(0, slash);
            return h.TrimEnd('.').ToLowerInvariant();
        }

        async Task<Profile> ShowForm(Profile existing)
        {
            fLabel.Text = existing != null ? existing.Label : "";
            fHost.Text = existing != null ? existing.Host : "github.com";
            fUser.Text = existing != null ? existing.Username : "";
            fName.Text = existing != null ? existing.Name : "";
            fEmail.Text = existing != null ? existing.Email : "";

            Profile result = null;
            Func<string, bool> validate = id =>
            {
                if (id != "save") return true;
                var host = NormalizeHost(fHost.Text);
                var user = fUser.Text.Trim();
                var name = fName.Text.Trim();
                var email = fEmail.Text.Trim();
                string err = null;
                if (host.Length == 0 || host.Contains(' ')) err = L.T("form.errHost");
                else if (user.Length == 0) err = L.T("form.errUser");
                else if (name.Length == 0) err = L.T("form.errName");
                else if (!email.Contains("@")) err = L.T("form.errEmail");
                else if (snap.Profiles.Any(x => x != existing && Eq(x.Host, host) && Eq(x.Username, user)))
                    err = L.F("form.errDup", user, host);
                if (err != null) { ShowError(err); return false; }
                result = new Profile { Label = fLabel.Text.Trim(), Host = host, Username = user, Name = name, Email = email };
                return true;
            };

            var r = await Ask(L.T(existing == null ? "k.new" : "k.edit"),
                L.T(existing == null ? "form.addTitle" : "form.editTitle"), null, true, "cancel", validate,
                new[] { "cancel", L.T("cancel"), "GhostButton" }, new[] { "save", L.T("save"), "PillButton" });
            return r == "save" ? result : null;
        }

        // ---------------------------------------------------------- Dialog overlay

        Task<string> Ask(string kicker, string title, string text, bool form, string cancelId,
                         Func<string, bool> validate, params string[][] buttons)
        {
            if (dlgTcs != null) dlgTcs.TrySetResult(dlgCancelId ?? "cancel");
            dlgKicker.Text = kicker.ToUpperInvariant();
            dlgTitle.Text = title;
            dlgText.Text = text ?? "";
            dlgText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
            formPanel.Visibility = form ? Visibility.Visible : Visibility.Collapsed;
            dlgError.Visibility = Visibility.Collapsed;
            busyBar.Visibility = Visibility.Collapsed;
            busyShift.BeginAnimation(TranslateTransform.XProperty, null);

            dlgButtons.Children.Clear();
            dlgDefaultId = null;
            foreach (var b in buttons)
            {
                var id = b[0];
                var btn = new Button { Content = b[1], Style = (Style)win.FindResource(b[2]), Margin = new Thickness(10, 0, 0, 0) };
                btn.Click += delegate { CloseDialog(id); };
                dlgButtons.Children.Add(btn);
                if (b[2] == "PillButton") dlgDefaultId = id;
            }
            dlgCancelId = cancelId;
            dlgValidate = validate;
            dlgTcs = new TaskCompletionSource<string>();
            ShowOverlay();
            if (form) win.Dispatcher.BeginInvoke(new Action(() => { fLabel.Focus(); }), System.Windows.Threading.DispatcherPriority.Input);
            else if (dlgButtons.Children.Count > 0) win.Dispatcher.BeginInvoke(new Action(() => dlgButtons.Children[dlgButtons.Children.Count - 1].Focus()), System.Windows.Threading.DispatcherPriority.Input);
            return dlgTcs.Task;
        }

        void ShowBusy(string kicker, string title, string text)
        {
            var _ = Ask(kicker, title, text, false, null, null);
            busyBar.Visibility = Visibility.Visible;
            busyShift.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(-110, 440, TimeSpan.FromSeconds(1.3)) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
        }

        void ShowError(string message)
        {
            dlgError.Text = message;
            dlgError.Visibility = Visibility.Visible;
        }

        void CloseDialog(string id)
        {
            if (dlgTcs == null) return;
            if (dlgValidate != null && !dlgValidate(id)) return;
            var tcs = dlgTcs;
            dlgTcs = null;
            HideOverlay();
            tcs.TrySetResult(id);
        }

        void ShowOverlay()
        {
            overlay.Visibility = Visibility.Visible;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            overlay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            dialogShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        }

        void HideOverlay()
        {
            busyShift.BeginAnimation(TranslateTransform.XProperty, null);
            if (dlgTcs != null) { var t = dlgTcs; dlgTcs = null; t.TrySetResult(dlgCancelId ?? "cancel"); }
            overlay.Visibility = Visibility.Collapsed;
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (overlay.Visibility != Visibility.Visible || dlgTcs == null) return;
            if (e.Key == Key.Escape && dlgCancelId != null) { CloseDialog(dlgCancelId); e.Handled = true; }
            else if (e.Key == Key.Enter && formPanel.Visibility == Visibility.Visible && dlgDefaultId != null)
            {
                CloseDialog(dlgDefaultId);
                e.Handled = true;
            }
        }
    }

    // ------------------------------------------------------------------ Entry point

    static class Program
    {
        [STAThread]
        static int Main()
        {
            var settings = Settings.Load();
            L.Lang = settings.Language == "de" || settings.Language == "en" ? settings.Language : L.SystemDefault();

            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            try
            {
                try { Git.Run("--version"); }
                catch (Exception)
                {
                    MessageBox.Show(L.T("err.gitMissing"), "Git User Switcher", MessageBoxButton.OK, MessageBoxImage.Error);
                    return 1;
                }

                var asm = Assembly.GetExecutingAssembly();
                Window win;
                using (var xaml = asm.GetManifestResourceStream("GitUserSwitcher.MainWindow.xaml"))
                    win = (Window)XamlReader.Load(xaml);
                using (var ico = asm.GetManifestResourceStream("GitUserSwitcher.app.ico"))
                {
                    if (ico != null)
                    {
                        var decoder = new IconBitmapDecoder(ico, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                        win.Icon = decoder.Frames.First(f => f.PixelWidth == 32);
                        ((Image)win.FindName("brandImg")).Source = decoder.Frames.OrderByDescending(f => f.PixelWidth).First();
                    }
                }
                new MainController(win, settings);
                return app.Run(win);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Git User Switcher – Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
