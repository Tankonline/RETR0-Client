// Project RETR0 - "RETR0 APK patcher.exe": a Windows window for retr0_patcher.py. Independently written.
//
// Pick your own Real Racing 3 14.0.1 APK, choose options, press Build. The exe itself patches nothing: it runs
// retr0_patcher.py with Python and shows its output. The scripts are taken from next to the exe (or patches\ beside
// it); if they are not there, the copy built into the exe is unpacked to %LOCALAPPDATA%\RETR0\apk_patcher\. The feature
// list comes from `retr0_patcher.py features`, so it always matches the scripts. Your APK is only read. A keystore
// password typed here goes to the build only through the RETR0_KS_PASS environment variable of that one run.
//
// Build: build_exe.cmd (the C# compiler that ships with Windows, .NET Framework 4.x). No other tools.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("RETR0 APK patcher")]
[assembly: System.Reflection.AssemblyProduct("Project RETR0")]
[assembly: System.Reflection.AssemblyVersion("0.4.4.0")]

namespace Retr0
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new PatcherForm());
        }
    }

    sealed class PatcherForm : Form
    {
        static readonly Regex ServerRx = new Regex(@"^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})(?::(\d{1,5}))?$");
        static readonly Regex FeatureRx = new Regex(@"^(\S+)\s+(on|off)\s+(.+)$");
        static readonly string[] AbiValues = { "both", "arm64", "armv7" };
        static readonly string[] SignedValues = { "debug", "none", "own" };

        readonly TextBox txtApk = new TextBox(), txtOut = new TextBox(), txtServer = new TextBox();
        readonly TextBox txtKs = new TextBox(), txtAlias = new TextBox(), txtPass = new TextBox { UseSystemPasswordChar = true };
        readonly CheckBox chkLan = new CheckBox { Text = "Also build the LAN client (RETR0 link: connects over Wi-Fi)", Checked = true, AutoSize = true };
        readonly ComboBox cboAbi = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
        readonly ComboBox cboSigned = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280 };
        readonly FlowLayoutPanel featurePanel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        readonly List<KeyValuePair<string, CheckBox>> features = new List<KeyValuePair<string, CheckBox>>();
        readonly Dictionary<string, bool> featureDefaults = new Dictionary<string, bool>();
        readonly FlowLayoutPanel ownPanel = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        readonly Button btnCheck = new Button { Text = "Check tools", AutoSize = true };
        readonly Button btnBuild = new Button { Text = "Build", AutoSize = true };
        readonly Label lblStatus = new Label { AutoSize = true, Anchor = AnchorStyles.Right };
        readonly RichTextBox log = new RichTextBox { ReadOnly = true, Dock = DockStyle.Fill, Font = new Font("Consolas", 9f), WordWrap = false, BackColor = Color.White };
        string python, pythonArgs, script;
        Process proc;

        public PatcherForm()
        {
            Text = "RETR0 APK patcher";
            Font = SystemFonts.MessageBoxFont;
            ClientSize = new Size(900, 780);
            MinimumSize = new Size(720, 640);
            StartPosition = FormStartPosition.CenterScreen;
            txtOut.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "RETR0 client");

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(root);

            // files
            var files = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 3, AutoSize = true };
            files.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            files.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            files.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            AddFileRow(files, 0, "Your RR3 14.0.1 APK", txtApk, PickApk);
            AddFileRow(files, 1, "Output folder", txtOut, PickOut);
            root.Controls.Add(files);

            // options
            var opt = new GroupBox { Text = "Options (the defaults give the standard RETR0 client)", Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8) };
            var ol = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
            ol.Controls.Add(new Label { Text = "Always applied: server redirect, store grants (nothing is sent to Google Play), player name.", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(3, 3, 3, 6) });
            ol.Controls.Add(featurePanel);
            cboAbi.Items.AddRange(new object[] { "Both (64-bit and 32-bit devices)", "64-bit devices only (arm64)", "32-bit devices only (armv7)" });
            cboAbi.SelectedIndex = 0;
            ol.Controls.Add(Row(new Label { Text = "Devices", Width = 110, TextAlign = ContentAlignment.MiddleLeft }, cboAbi));
            chkLan.CheckedChanged += delegate { txtServer.Enabled = chkLan.Checked; };
            ol.Controls.Add(chkLan);
            txtServer.Width = 200;
            ol.Controls.Add(Row(new Label { Text = "Server address", Width = 110, TextAlign = ContentAlignment.MiddleLeft }, txtServer,
                new Label { Text = "empty = find the server on your network; or an IPv4 address[:port], e.g. 203.0.113.5", AutoSize = true, ForeColor = Color.DimGray, Padding = new Padding(0, 5, 0, 0) }));
            cboSigned.Items.AddRange(new object[] { "Debug key (installs on any device)", "None (in-place swap copies only)", "My own keystore" });
            cboSigned.SelectedIndex = 0;
            cboSigned.SelectedIndexChanged += delegate { ownPanel.Visible = cboSigned.SelectedIndex == 2; };
            ol.Controls.Add(Row(new Label { Text = "Signed copies", Width = 110, TextAlign = ContentAlignment.MiddleLeft }, cboSigned));
            txtKs.Width = 260; txtAlias.Width = 110; txtPass.Width = 110;
            var ksBrowse = new Button { Text = "Browse…", AutoSize = true };
            ksBrowse.Click += delegate
            {
                using (var d = new OpenFileDialog { Title = "Your keystore", Filter = "Keystore (*.jks;*.keystore;*.p12)|*.jks;*.keystore;*.p12|All files (*.*)|*.*" })
                    if (d.ShowDialog(this) == DialogResult.OK) txtKs.Text = d.FileName;
            };
            ownPanel.Controls.AddRange(new Control[] { Lbl("Keystore"), txtKs, ksBrowse, Lbl("Alias"), txtAlias, Lbl("Password"), txtPass });
            ownPanel.Visible = false;
            ol.Controls.Add(ownPanel);
            var reset = new Button { Text = "Reset to defaults", AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
            reset.Click += delegate { ResetOptions(); };
            ol.Controls.Add(reset);
            opt.Controls.Add(ol);
            root.Controls.Add(opt);

            // buttons
            var bar = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 8, 0, 4) };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            var btnOpen = new Button { Text = "Open output folder", AutoSize = true };
            btnCheck.Click += delegate { Check(); };
            btnBuild.Click += delegate { Build(); };
            btnOpen.Click += delegate
            {
                if (Directory.Exists(txtOut.Text)) Process.Start("explorer.exe", "\"" + txtOut.Text + "\"");
                else MessageBox.Show(this, "The output folder does not exist yet.", Text);
            };
            buttons.Controls.AddRange(new Control[] { btnCheck, btnBuild, btnOpen });
            bar.Controls.Add(buttons, 0, 0);
            bar.Controls.Add(lblStatus, 1, 0);
            root.Controls.Add(bar);
            root.Controls.Add(log);

            Write("Pick your own Real Racing 3 14.0.1 APK and an output folder, then Check tools and Build.\r\n" +
                  "Nothing is downloaded or sent anywhere; your APK is only read.\r\n", null);
            Shown += delegate { FindPythonAndScript(); LoadFeatures(); };
        }

        // ---------------------------------------------------------------------------------------------------- layout
        static Label Lbl(string t) { return new Label { Text = t, AutoSize = true, Padding = new Padding(6, 6, 0, 0) }; }

        static FlowLayoutPanel Row(params Control[] cs)
        {
            var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
            f.Controls.AddRange(cs);
            return f;
        }

        void AddFileRow(TableLayoutPanel t, int row, string label, TextBox box, Action pick)
        {
            t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            box.Dock = DockStyle.Fill;
            t.Controls.Add(box, 1, row);
            var b = new Button { Text = "Browse…", AutoSize = true };
            b.Click += delegate { pick(); };
            t.Controls.Add(b, 2, row);
        }

        void PickApk()
        {
            using (var d = new OpenFileDialog { Title = "Your Real Racing 3 14.0.1 APK", Filter = "APK (*.apk)|*.apk|All files (*.*)|*.*" })
                if (d.ShowDialog(this) == DialogResult.OK) txtApk.Text = d.FileName;
        }

        void PickOut()
        {
            using (var d = new FolderBrowserDialog { Description = "Folder for the built RETR0 client APKs" })
                if (d.ShowDialog(this) == DialogResult.OK) txtOut.Text = d.SelectedPath;
        }

        void ResetOptions()
        {
            foreach (var f in features) f.Value.Checked = featureDefaults[f.Key];
            cboAbi.SelectedIndex = 0; cboSigned.SelectedIndex = 0; chkLan.Checked = true; txtServer.Text = "";
        }

        // ------------------------------------------------------------------------------------------ python, script
        void FindPythonAndScript()
        {
            string here = AppDomain.CurrentDomain.BaseDirectory;
            foreach (var c in new[] { Path.Combine(here, "retr0_patcher.py"), Path.Combine(here, @"patches\retr0_patcher\retr0_patcher.py"),
                                      Path.Combine(here, @"..\retr0_patcher\retr0_patcher.py") })
                if (File.Exists(c)) { script = Path.GetFullPath(c); break; }
            if (script == null) script = UnpackBuiltInScripts();
            if (script == null)
                Write("! retr0_patcher.py not found, and this exe has no built-in copy. Keep the exe next to the patches folder.\r\n", Color.Firebrick);

            // Candidates in order; each is tried and must report Python 3.10 or newer (this skips the Microsoft Store
            // stub and old copies bundled with other programs).
            var cands = new List<KeyValuePair<string, string>>();
            string env = Environment.GetEnvironmentVariable("RETR0_PYTHON");
            if (!string.IsNullOrEmpty(env)) cands.Add(new KeyValuePair<string, string>(env, ""));
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            cands.Add(new KeyValuePair<string, string>(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "py.exe"), "-3 "));
            cands.Add(new KeyValuePair<string, string>(Path.Combine(local, @"Programs\Python\Launcher\py.exe"), "-3 "));
            cands.Add(new KeyValuePair<string, string>(Path.Combine(local, @"Python\bin\python.exe"), ""));
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                if (dir.Trim().Length == 0) continue;
                try
                {
                    cands.Add(new KeyValuePair<string, string>(Path.Combine(dir.Trim().Trim('"'), "py.exe"), "-3 "));
                    cands.Add(new KeyValuePair<string, string>(Path.Combine(dir.Trim().Trim('"'), "python.exe"), ""));
                }
                catch (ArgumentException) { }
            }
            var tried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in cands)
            {
                if (!tried.Add(c.Key + "|" + c.Value) || !File.Exists(c.Key)) continue;
                if (PythonOk(c.Key, c.Value)) { python = c.Key; pythonArgs = c.Value; break; }
            }
            if (python == null)
                Write("! Python 3.10 or newer not found. Install it from python.org, or set RETR0_PYTHON to the full path " +
                      "of python.exe, then restart this window.\r\n", Color.Firebrick);
            else
                Write("Python: " + python + (pythonArgs.Length > 0 ? " " + pythonArgs.Trim() : "") + "\r\n", Color.DimGray);
        }

        // The patch scripts are embedded at build time (build_exe.cmd, resource names "patches/..."). Used when the
        // exe runs on its own, e.g. opened straight from the zip, which copies only the exe to a temp folder.
        string UnpackBuiltInScripts()
        {
            var asm = System.Reflection.Assembly.GetExecutingAssembly();
            string dest = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"RETR0\apk_patcher\" + asm.GetName().Version);
            int n = 0;
            try
            {
                foreach (string name in asm.GetManifestResourceNames())
                {
                    if (!name.StartsWith("patches/")) continue;
                    string path = Path.Combine(dest, name.Replace('/', '\\'));
                    byte[] data;
                    using (var s = asm.GetManifestResourceStream(name))
                    using (var ms = new MemoryStream()) { s.CopyTo(ms); data = ms.ToArray(); }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (!File.Exists(path) || !BytesEqual(File.ReadAllBytes(path), data)) File.WriteAllBytes(path, data);
                    n++;
                }
            }
            catch (Exception e) { Write("! could not unpack the built-in patch scripts: " + e.Message + "\r\n", Color.Firebrick); return null; }
            string p = Path.Combine(dest, @"patches\retr0_patcher\retr0_patcher.py");
            if (n == 0 || !File.Exists(p)) return null;
            Write("Using the patch scripts built into this exe (" + n + " files, unpacked to " + dest + ").\r\n", Color.DimGray);
            return p;
        }

        static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static bool PythonOk(string exe, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args + "-c \"import sys; print(sys.version_info >= (3, 10))\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(psi))
                {
                    var outTask = p.StandardOutput.ReadToEndAsync();
                    p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(15000)) { try { p.Kill(); } catch (Exception) { } return false; }
                    return p.ExitCode == 0 && outTask.Result.Trim() == "True";
                }
            }
            catch (Exception) { return false; }
        }

        void LoadFeatures()
        {
            if (python == null || script == null)
            {
                featurePanel.Controls.Add(new Label { Text = "The feature choices appear here once Python and the patch scripts are found (see the log below).",
                    AutoSize = true, ForeColor = Color.Firebrick });
                return;
            }
            try
            {
                var psi = NewStartInfo("features");
                using (var p = Process.Start(psi))
                {
                    string all = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(30000);
                    foreach (var line in all.Split('\n'))
                    {
                        var m = FeatureRx.Match(line.TrimEnd('\r'));
                        if (!m.Success) continue;
                        var cb = new CheckBox { Text = m.Groups[3].Value.Trim(), Checked = m.Groups[2].Value == "on", AutoSize = true };
                        features.Add(new KeyValuePair<string, CheckBox>(m.Groups[1].Value, cb));
                        featureDefaults[m.Groups[1].Value] = cb.Checked;
                        featurePanel.Controls.Add(cb);
                    }
                }
                if (features.Count == 0) Write("! could not read the feature list from retr0_patcher.py features\r\n", Color.Firebrick);
            }
            catch (Exception e) { Write("! could not run Python: " + e.Message + "\r\n", Color.Firebrick); }
        }

        ProcessStartInfo NewStartInfo(string args)
        {
            var psi = new ProcessStartInfo(python, pythonArgs + "-u " + Q(script) + " " + args)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            };
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            return psi;
        }

        static string Q(string s) { return "\"" + s.Replace("\"", "") + "\""; }

        // ------------------------------------------------------------------------------------------------- running
        void Check()
        {
            string args = "check";
            if (txtApk.Text.Trim().Length > 0) args += " --apk " + Q(txtApk.Text.Trim());
            Run(args, "Check tools", null);
        }

        void Build()
        {
            string apk = txtApk.Text.Trim(), outDir = txtOut.Text.Trim();
            if (apk.Length == 0 || !File.Exists(apk) || outDir.Length == 0) { MessageBox.Show(this, "Choose your APK and an output folder first.", Text); return; }
            var sb = new StringBuilder("build --apk " + Q(apk) + " --out " + Q(outDir));
            if (!chkLan.Checked) sb.Append(" --no-lan");
            var off = new List<string>();
            foreach (var f in features) if (!f.Value.Checked) off.Add(f.Key);
            if (off.Count > 0) sb.Append(" --without " + string.Join(",", off.ToArray()));
            string abi = AbiValues[Math.Max(0, cboAbi.SelectedIndex)];
            if (abi != "both") sb.Append(" --abi " + abi);
            string server = txtServer.Text.Trim();
            if (chkLan.Checked && server.Length > 0)
            {
                if (!ValidServer(server))
                {
                    MessageBox.Show(this, "The server address must be an IPv4 address with an optional port, for example 203.0.113.5 or 203.0.113.5:8780.", Text);
                    return;
                }
                sb.Append(" --server " + server);
            }
            string signed = SignedValues[Math.Max(0, cboSigned.SelectedIndex)];
            string pass = null;
            if (signed != "debug") sb.Append(" --signed " + signed);
            if (signed == "own")
            {
                if (!File.Exists(txtKs.Text.Trim()) || txtAlias.Text.Trim().Length == 0 || txtPass.Text.Length == 0)
                {
                    MessageBox.Show(this, "Choose your keystore file and enter its alias and password.", Text);
                    return;
                }
                sb.Append(" --keystore " + Q(txtKs.Text.Trim()) + " --ks-alias " + Q(txtAlias.Text.Trim()));
                pass = txtPass.Text;
            }
            Run(sb.ToString(), "Build", pass);
        }

        static bool ValidServer(string s)
        {
            var m = ServerRx.Match(s);
            if (!m.Success) return false;
            for (int i = 1; i <= 4; i++) if (int.Parse(m.Groups[i].Value) > 255) return false;
            if (m.Groups[5].Success) { int port = int.Parse(m.Groups[5].Value); if (port < 1 || port > 65535) return false; }
            return true;
        }

        void Run(string args, string title, string ksPass)
        {
            if (proc != null) return;
            if (python == null || script == null) { Write("! Python or retr0_patcher.py is missing (see above).\r\n", Color.Firebrick); return; }
            var psi = NewStartInfo(args);
            if (ksPass != null) psi.EnvironmentVariables["RETR0_KS_PASS"] = ksPass;
            Write("\r\n> " + title + "\r\n", Color.SteelBlue);
            btnCheck.Enabled = btnBuild.Enabled = false;
            lblStatus.Text = title + "…";
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            DataReceivedEventHandler onLine = (s, e) => { if (e.Data != null) BeginInvoke((Action)(() => WriteLine(e.Data))); };
            p.OutputDataReceived += onLine;
            p.ErrorDataReceived += onLine;
            p.Exited += delegate
            {
                p.WaitForExit();                       // flush the output events
                int code = p.ExitCode;
                BeginInvoke((Action)(() =>
                {
                    proc = null;
                    btnCheck.Enabled = btnBuild.Enabled = true;
                    lblStatus.Text = title + ": " + (code == 0 ? "done" : "failed (exit " + code + ")");
                    Write("< " + title + " finished (exit " + code + ")\r\n", code == 0 ? Color.SeaGreen : Color.Firebrick);
                }));
            };
            try
            {
                p.Start();
                proc = p;
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
            }
            catch (Exception e)
            {
                btnCheck.Enabled = btnBuild.Enabled = true;
                lblStatus.Text = "";
                Write("! could not start Python: " + e.Message + "\r\n", Color.Firebrick);
            }
        }

        void WriteLine(string line)
        {
            Color? c = null;
            if (line.StartsWith("!") || line.Contains(" MISS ")) c = Color.Firebrick;
            else if (line.StartsWith("Done") || line.StartsWith("Ready")) c = Color.SeaGreen;
            Write(line + "\r\n", c);
        }

        void Write(string text, Color? color)
        {
            log.SelectionStart = log.TextLength;
            log.SelectionLength = 0;
            log.SelectionColor = color ?? Color.Black;
            log.AppendText(text);
            log.SelectionColor = Color.Black;
            log.ScrollToCaret();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (proc != null && MessageBox.Show(this, "A build is still running. Close anyway? (The build stops.)", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.No)
            {
                e.Cancel = true;
                return;
            }
            try { if (proc != null && !proc.HasExited) proc.Kill(); } catch (Exception) { }
            base.OnFormClosing(e);
        }
    }
}
