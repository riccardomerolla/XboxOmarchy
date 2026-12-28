using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Gaming.Input;
using Windows.Storage;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace XboxVmHost
{
    // Opening the app opens Omarchy. The first time its image is downloaded (OmarchyImage.cs), and it becomes a machine like the
    // others, started with DirectStart. The menu is still there: hold View (or Esc) while the app opens.
    //
    // Files in LocalState: omarchy.cfg (number of Omarchy's machine), menukey.cfg (another button or key for the menu),
    // menu.on (empty: always the menu, as before), omarchy-source.cfg (another place to download from, for tests: address, SHA-256).
    public sealed partial class MainPage
    {
        // The folder with the pieces, and the SHA-256 of omarchy.list in it (guest/pieces.py prints it).
        // Empty: there is no image to download yet, and the app opens with the menu.
        private const string OmarchyUrl = "";
        private const string OmarchyListSha = "";

        private static string OmarchyCfgPath { get { return Local("omarchy.cfg"); } }
        private static string OmarchyStartingPath { get { return Local("omarchy.starting"); } }     // there while Omarchy starts
        private static string OmarchyWrongPath { get { return Local("omarchy.wrong"); } }           // why the last start failed

        private DispatcherTimer _omKeys;
        private CancellationTokenSource _omStop;
        private TaskCompletionSource<bool> _omAgain;
        private bool _omMenu, _omRunning, _omReady, _omResumed;
        private DateTime _omBegan;

        private async void OpenOmarchy()
        {
            string why = null;
            try
            {
                why = OmarchyTrouble();
                if (why == null && !File.Exists(Local("menu.on"))) why = await RunOmarchy();
            }
            catch (Exception ex) { why = ex.GetType().Name + ": " + ex.Message; }
            if (_omRunning) return;
            StopOmarchyKeys();
            OmarchyGrid.Visibility = Visibility.Collapsed;
            MainGrid.Visibility = Visibility.Visible;
            if (why != null) Log("Omarchy did not start: " + why + "\nClose the app and open it again to try once more.");
            RefreshStatus();
            FocusFirstButton();
        }

        // Did the last start fail? Then the menu opens once, so that the app does not start the same thing over and over.
        private static string OmarchyTrouble()
        {
            string why = null;
            if (File.Exists(OmarchyWrongPath)) why = File.ReadAllText(OmarchyWrongPath);
            else if (File.Exists(OmarchyStartingPath)) why = "the app ended while Omarchy was starting. The messages are above.";
            File.Delete(OmarchyWrongPath);
            File.Delete(OmarchyStartingPath);
            return why;
        }

        // Returns why Omarchy cannot start, or null when it runs or the person chose the menu.
        private async Task<string> RunOmarchy()
        {
            string url = OmarchyUrl, sha = OmarchyListSha;
            string other = Local("omarchy-source.cfg");
            if (File.Exists(other))
            {
                string[] l = File.ReadAllText(other).Split(new char[] { '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (l.Length != 2) return "omarchy-source.cfg needs the address and the SHA-256 of omarchy.list.";
                url = l[0].EndsWith("/") ? l[0] : l[0] + "/";
                sha = l[1].ToLowerInvariant();
            }
            int slot = OmarchySlot();
            if (slot == 0 && url.Length == 0) return null;

            OmarchyGrid.Visibility = Visibility.Visible;
            MainGrid.Visibility = Visibility.Collapsed;     // or the controller presses its buttons behind this screen
            OmarchySay("Starting", "", -1);
            OmarchyHint.Text = "Hold " + OmarchyKeyName() + " for the menu";
            _omKeys = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _omKeys.Tick += (s, e) => { if (!_omMenu && OmarchyKeyDown()) OmarchyKey(); };
            _omKeys.Start();
            await Task.Delay(1500);         // time to hold the key: a controller is only seen after a moment
            if (_omMenu) return null;

            while (slot == 0)
            {
                string wrong;
                try { slot = await InstallOmarchy(url, sha); continue; }
                catch (OperationCanceledException) { return null; }
                catch (OmarchyProblem ex) { wrong = ex.Message; }
                catch (Exception ex) { wrong = "Something went wrong: " + ex.GetType().Name + ": " + ex.Message; }
                Log("Omarchy: " + wrong);
                OmarchySay("Omarchy is not installed yet", wrong, -1);
                _omAgain = new TaskCompletionSource<bool>();
                OmarchyAgain.Visibility = Visibility.Visible;
                OmarchyAgain.Focus(FocusState.Keyboard);
                bool again = await _omAgain.Task;
                OmarchyAgain.Visibility = Visibility.Collapsed;
                if (!again) return null;
            }
            if (_omMenu) return null;
            Machine m = Machines().Find(x => x.Slot == slot);
            if (m == null) return "its disk is gone.";
            ChooseMachine(m);
            StopOmarchyKeys();
            _omResumed = StateValid();
            if (!_omResumed) DeleteState();
            _omRunning = true;
            _omReady = false;
            _omBegan = DateTime.UtcNow;
            File.WriteAllText(OmarchyStartingPath, "1");
            OmarchySay(_omResumed ? "Continuing where you left off" : "Starting", "", -1);
            OmarchyHint.Text = OmarchyKeyName() + " shows Linux's own messages";
            if (_omResumed) ResumeButton_Click(null, null); else BootDiskButton_Click(null, null);
            if (_vmActive) return null;
            _omRunning = false;
            File.Delete(OmarchyStartingPath);
            return "the messages above say why.";
        }

        private void OmarchySay(string title, string text, double part)
        {
            OmarchyTitle.Text = title;
            OmarchyText.Text = text;
            OmarchyBar.IsIndeterminate = part < 0;
            OmarchyBar.Value = Math.Max(0, part);
        }

        private void OmarchyAgain_Click(object sender, RoutedEventArgs e) { if (_omAgain != null) _omAgain.TrySetResult(true); }

        // ---- the button for the menu ----
        private static readonly string[] OmarchyPads = { "View", "Menu", "X", "Y", "LeftShoulder", "RightShoulder", "LeftThumbstick", "RightThumbstick" };
        private static readonly GamepadButtons[] OmarchyPadButtons = { GamepadButtons.View, GamepadButtons.Menu, GamepadButtons.X, GamepadButtons.Y,
            GamepadButtons.LeftShoulder, GamepadButtons.RightShoulder, GamepadButtons.LeftThumbstick, GamepadButtons.RightThumbstick };
        private static readonly string[] OmarchyKeyNames = { "Esc", "Tab", "Space", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" };
        private static readonly VirtualKey[] OmarchyKeys = { VirtualKey.Escape, VirtualKey.Tab, VirtualKey.Space, VirtualKey.F1, VirtualKey.F2, VirtualKey.F3,
            VirtualKey.F4, VirtualKey.F5, VirtualKey.F6, VirtualKey.F7, VirtualKey.F8, VirtualKey.F9, VirtualKey.F10, VirtualKey.F11, VirtualKey.F12 };

        private List<int> _omPadUse, _omKeyUse;

        // menukey.cfg: names from the lists above, for example "Y F2". Without a name that is known: View and Esc.
        private void ReadOmarchyKeys()
        {
            if (_omPadUse != null) return;
            _omPadUse = new List<int>(); _omKeyUse = new List<int>();
            try
            {
                string f = Local("menukey.cfg");
                if (File.Exists(f))
                    foreach (string w in File.ReadAllText(f).Split(new char[] { ' ', ',', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        int p = Array.FindIndex(OmarchyPads, x => string.Equals(x, w, StringComparison.OrdinalIgnoreCase));
                        int k = Array.FindIndex(OmarchyKeyNames, x => string.Equals(x, w, StringComparison.OrdinalIgnoreCase));
                        if (p >= 0) _omPadUse.Add(p);
                        if (k >= 0) _omKeyUse.Add(k);
                    }
            }
            catch { }
            if (_omPadUse.Count + _omKeyUse.Count == 0) { _omPadUse.Add(0); _omKeyUse.Add(0); }
        }

        private string OmarchyKeyName()
        {
            ReadOmarchyKeys();
            var n = new List<string>();
            foreach (int i in _omPadUse) n.Add(OmarchyPads[i]);
            foreach (int i in _omKeyUse) n.Add(OmarchyKeyNames[i]);
            return string.Join(" or ", n);
        }

        private bool OmarchyKeyDown()
        {
            ReadOmarchyKeys();
            try
            {
                foreach (Gamepad g in Gamepad.Gamepads)
                {
                    GamepadButtons b = g.GetCurrentReading().Buttons;
                    foreach (int i in _omPadUse) if ((b & OmarchyPadButtons[i]) != 0) return true;
                }
                foreach (int i in _omKeyUse)
                    if ((Window.Current.CoreWindow.GetAsyncKeyState(OmarchyKeys[i]) & CoreVirtualKeyStates.Down) != 0) return true;
            }
            catch { }
            return false;
        }

        // The pieces that have arrived stay: the download goes on when the app is opened again.
        private void OmarchyKey()
        {
            _omMenu = true;
            if (_omStop != null) _omStop.Cancel();
            if (_omAgain != null) _omAgain.TrySetResult(false);
        }

        private void StopOmarchyKeys() { if (_omKeys != null) _omKeys.Stop(); _omKeys = null; }

        // ---- the first time ----
        // Which machine is Omarchy? 0: none. After the app was removed and installed again, only the Dev storage still knows.
        private static int OmarchySlot()
        {
            int n;
            foreach (string f in new string[] { OmarchyCfgPath, DevOk ? DevDir + "\\omarchy.cfg" : null })
            {
                if (f == null || !File.Exists(f) || !int.TryParse(File.ReadAllText(f).Trim(), out n) || n < 1 || n > MachinesMax || !DiskExists(DiskPathOf(n))) continue;
                if (f != OmarchyCfgPath || !File.Exists(OwnCfgOf("boot.kernel", n)))
                {
                    if (!InDev(DiskPathOf(n))) continue;
                    foreach (string b in BootFiles)
                    {
                        if (!File.Exists(DevDir + "\\omarchy-" + b)) return 0;
                        File.Copy(DevDir + "\\omarchy-" + b, OwnCfgOf(b, n), true);
                    }
                    OmarchySettings(n);
                    File.WriteAllText(OmarchyCfgPath, n.ToString());
                }
                return n;
            }
            return 0;
        }

        // Its machine was deleted: the number may go to another one
        private static void ForgetOmarchy(int slot)
        {
            foreach (string dir in new string[] { Local("") + "\\", DevOk ? DevDir + "\\" : null })
                try
                {
                    if (dir == null || !File.Exists(dir + "omarchy.cfg") || File.ReadAllText(dir + "omarchy.cfg").Trim() != slot.ToString()) continue;
                    File.Delete(dir + "omarchy.cfg");
                    foreach (string b in BootFiles) File.Delete(dir + "omarchy-" + b);
                }
                catch { }
        }

        private static void OmarchySettings(int slot)
        {
            string[] s = { "ram.cfg", "2816", "smp.cfg", "3", "diskmode.cfg", "1", "screen.cfg", "1280x720", "own.cfg", "1" };
            for (int i = 0; i < s.Length; i += 2) File.WriteAllText(OwnCfgOf(s[i], slot), s[i + 1]);
            File.Delete(OwnCfgOf("cpu.cfg", slot));
            File.WriteAllText(NetFlagPath, "1");
            File.WriteAllText(SoundFlagPath, "1");
        }

        private async Task<int> InstallOmarchy(string url, string sha)
        {
            _omStop = new CancellationTokenSource();
            CancellationToken stop = _omStop.Token;
            if (_omMenu) _omStop.Cancel();
            OmarchySay("Getting Omarchy", "Asking for the image", -1);
            var awake = new Windows.System.Display.DisplayRequest();
            awake.RequestActive();
            var http = OmarchyImage.NewClient();
            var watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            try
            {
                OmarchyImage img = await OmarchyImage.Load(http, url, sha, stop);

                // A download that was begun goes on where it is; a new one goes where there is more room.
                bool dev = DevOk && File.Exists(DevDir + "\\omarchy.part") || !File.Exists(Local("omarchy.part")) && BestArea();
                string dir = dev ? DevDir : ApplicationData.Current.LocalFolder.Path;
                string part = Path.Combine(dir, "omarchy.part"), notes = Path.Combine(dir, "omarchy.notes");
                long need = img.BytesToWrite(part, notes) + 512L * 1024 * 1024, free = AreaFree(dev);
                if (free >= 0 && free < need)
                    throw new OmarchyProblem("Omarchy needs " + GbText(need) + " of free space, and the " + AreaName(dev) + " has " + GbText(free) + "." +
                        (DevOk ? " Delete a machine in the menu, or make the Dev storage bigger in Dev Home (this can remove the app: install it again afterwards)."
                               : " The Dev storage cannot be used (" + _devWhy + ")."));

                var seen = new Queue<KeyValuePair<DateTime, long>>();
                watch.Tick += (s, e) =>
                {
                    long done = img.Done, total = Math.Max(1, img.Total);
                    seen.Enqueue(new KeyValuePair<DateTime, long>(DateTime.UtcNow, done));
                    while (seen.Count > 40) seen.Dequeue();
                    KeyValuePair<DateTime, long> then = seen.Peek();
                    double sec = (DateTime.UtcNow - then.Key).TotalSeconds, rate = sec < 8 ? 0 : (done - then.Value) / sec;
                    string left = rate < 1000 ? "" : ", " + OmarchyTime((total - done) / rate) + " left";
                    OmarchySay("Getting Omarchy", (done * 100 / total) + " %" + left + "\nOnly this first time. You can close the app: it goes on where it stopped.", done / (double)total);
                };
                watch.Start();
                Dictionary<string, byte[]> boot = await img.Download(part, notes, (p, size) => CreateRawDisk(p, size), stop);
                watch.Stop();
                OmarchySay("Getting Omarchy", "Almost done", 1);
                int slot = await Task.Run(() => FinishOmarchy(part, notes, boot));
                List<Machine> all = Machines();
                Machine m = all.Find(x => x.Slot == slot);
                if (m != null && m.Name.Length == 0) { m.Name = FreeName("Omarchy", all, slot); SaveMachines(all); }
                Log("Omarchy " + img.Version + " is installed on the " + AreaName(dev) + ", machine " + slot + ".");
                return slot;
            }
            finally
            {
                watch.Stop();
                http.Dispose();
                try { awake.RequestRelease(); } catch { }
            }
        }

        private static string OmarchyTime(double sec) { return sec < 90 ? "about a minute" : "about " + (int)Math.Ceiling(sec / 60) + " minutes"; }

        // The disk gets its name last. If the app ends before that, the next start does these steps again.
        private static int FinishOmarchy(string part, string notes, Dictionary<string, byte[]> boot)
        {
            int slot = 1;
            while (slot <= MachinesMax && (File.Exists(Local(DiskName(slot))) || DevOk && File.Exists(DevDir + "\\" + DiskName(slot)))) slot++;
            if (slot > MachinesMax) throw new OmarchyProblem("There are too many machines. Delete one in the menu.");
            bool dev = InDev(part);
            foreach (string b in BootFiles)
            {
                File.WriteAllBytes(OwnCfgOf(b, slot), boot[b]);
                if (dev) File.WriteAllBytes(DevDir + "\\omarchy-" + b, boot[b]);
            }
            OmarchySettings(slot);
            File.WriteAllText(OmarchyCfgPath, slot.ToString());
            if (dev) File.WriteAllText(DevDir + "\\omarchy.cfg", slot.ToString());
            File.Move(part, Path.Combine(Path.GetDirectoryName(part), DiskName(slot)));
            File.Delete(notes);
            return slot;
        }

        // ---- while it runs ----
        // Once a second. The progress screen goes away when Omarchy's desktop is there (guest/overlay: omarchy-xbox/report).
        private void WatchOmarchy()
        {
            if (!_omRunning || _omReady) return;
            string last = "";
            if (_omResumed) { if (_gotFrame && !_resuming) OmarchyIsReady(); }
            else
            {
                try
                {
                    if (File.Exists(SerialLogPath))
                        foreach (string l in ReadSharedText(SerialLogPath).Split('\n'))
                        {
                            int at = l.IndexOf("omarchy-xbox: ", StringComparison.Ordinal);
                            if (at < 0) continue;
                            string s = l.Substring(at + 14).Trim();
                            if (s.StartsWith("desktop after") || s.StartsWith("login prompt after") || s.StartsWith("FAILED")) { OmarchyIsReady(); return; }
                            if (s.StartsWith("started")) last = "Linux is up, the desktop comes next";
                            else if (s.StartsWith("Hyprland")) last = "The desktop is being drawn";
                        }
                }
                catch { }
            }
            if (OmarchyGrid.Visibility != Visibility.Visible) return;
            if (OmarchyKeyDown()) { OmarchyGrid.Visibility = Visibility.Collapsed; return; }
            var t = DateTime.UtcNow - _omBegan;
            OmarchyText.Text = (last.Length > 0 ? last : "Linux is starting") + "\n" + (int)t.TotalMinutes + ":" + t.Seconds.ToString("00");
        }

        private void OmarchyIsReady()
        {
            _omReady = true;
            OmarchyGrid.Visibility = Visibility.Collapsed;
            try { File.Delete(OmarchyStartingPath); } catch { }
            Log("Omarchy was ready after " + (int)(DateTime.UtcNow - _omBegan).TotalSeconds + " s.");
        }

        // Omarchy was switched off: the app closes. False: something went wrong, and the app starts again with the menu.
        private bool OmarchyEnded()
        {
            if (!_omRunning) return false;
            _omRunning = false;
            double ran = (DateTime.UtcNow - _omBegan).TotalSeconds;
            try { File.Delete(OmarchyStartingPath); } catch { }
            if (!_omReady && !_stopAsked && (_vmResult != 0 || ran < 60))
            {
                try { File.WriteAllText(OmarchyWrongPath, "it ended after " + (int)ran + " s, before the desktop was there (code " + _vmResult + "). The messages are above."); } catch { }
                return false;
            }
            Application.Current.Exit();
            return true;
        }

        // The person closed the app, or the Xbox did: not a failed start
        private void OmarchySuspended(object sender, Windows.ApplicationModel.SuspendingEventArgs e)
        {
            try { File.Delete(OmarchyStartingPath); } catch { }
        }
    }
}
