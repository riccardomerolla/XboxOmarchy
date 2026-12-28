using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Networking.Sockets;
using Windows.Security.ExchangeActiveSyncProvisioning;
using Windows.Storage.Streams;
using Windows.System;
using Windows.System.Profile;

namespace XboxVmHost
{
    // A small read-only web page with the app's state and logs, so a problem can be looked at from a computer:
    //   http://<address of the Xbox>:9190/        everything it can show
    // It only answers GET, changes nothing, and has no password: anyone in the home network can read it.
    // Turn it off by putting an empty file named "diagnostics.off" into LocalState.
    internal static class Diagnostics
    {
        private const string Port = "9190";
        private const int MaxText = 256 * 1024;
        private static StreamSocketListener _listener;      // kept here, otherwise it would be cleaned up
        private static Dictionary<string, string> _files;   // page name -> file
        private static readonly DateTime Started = DateTime.UtcNow;

        // Returns a line for the log.
        public static async Task<string> StartAsync(string folder, Dictionary<string, string> files)
        {
            if (_listener != null) return "Diagnostics page: already on.";
            if (File.Exists(Path.Combine(folder, "diagnostics.off"))) return "Diagnostics page: off (diagnostics.off is in LocalState).";
            _files = files;
            var l = new StreamSocketListener();
            l.ConnectionReceived += async (s, e) => { await AnswerAsync(e.Socket); };
            try { await l.BindServiceNameAsync(Port); }
            catch (Exception ex) { l.Dispose(); return "Diagnostics page: could not start: " + ex.Message; }
            _listener = l;
            return "Diagnostics page: http://<this Xbox>:" + Port + "/ (read-only, no password)";
        }

        private static async Task AnswerAsync(StreamSocket socket)
        {
            try
            {
                using (socket)
                {
                    string request = await ReadRequestAsync(socket);
                    string status = "200 OK", type = "text/plain", body;
                    try { body = Page(request, ref status, ref type); }
                    catch (Exception ex) { status = "500 Internal Server Error"; body = ex.GetType().Name + ": " + ex.Message; }
                    byte[] data = Encoding.UTF8.GetBytes(body);
                    byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type + "; charset=utf-8\r\nContent-Length: " + data.Length +
                                                          "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n");
                    using (var w = new DataWriter(socket.OutputStream))
                    {
                        w.WriteBytes(head);
                        w.WriteBytes(data);
                        await w.StoreAsync();
                        await w.FlushAsync();
                        w.DetachStream();
                    }
                }
            }
            catch { }       // the other side went away
        }

        private static async Task<string> ReadRequestAsync(StreamSocket socket)
        {
            var text = new StringBuilder();
            using (var r = new DataReader(socket.InputStream))
            {
                r.InputStreamOptions = InputStreamOptions.Partial;
                while (text.Length < 8192 && text.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) < 0)
                {
                    uint n = await r.LoadAsync(2048);
                    if (n == 0) break;
                    byte[] b = new byte[n];
                    r.ReadBytes(b);
                    text.Append(Encoding.ASCII.GetString(b));
                }
                r.DetachStream();
            }
            return text.ToString();
        }

        private static string Page(string request, ref string status, ref string type)
        {
            string[] first = request.Split(new[] { '\r' }, 2)[0].Split(' ');
            if (first.Length < 2 || first[0] != "GET") { status = "405 Method Not Allowed"; return "This page can only be read."; }
            string path = first[1].Split('?')[0].Trim('/');
            string file;
            if (path == "") return "/status\n" + string.Concat(_files.Keys.Select(k => "/" + k + "\n"));
            if (path == "status") { type = "application/json"; return Status(); }
            if (_files.TryGetValue(path, out file)) return File.Exists(file) ? Tail(file) : "(nothing there yet)";
            status = "404 Not Found";
            return "No such page.";
        }

        // The end of a file that the engine may be writing to at the same time
        private static string Tail(string file)
        {
            using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (f.Length > MaxText) f.Seek(-MaxText, SeekOrigin.End);
                using (var r = new StreamReader(f, Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        private static string Status()
        {
            var v = Package.Current.Id.Version;
            ulong os;
            ulong.TryParse(AnalyticsInfo.VersionInfo.DeviceFamilyVersion, out os);
            var lines = new List<string>
            {
                Item("app", v.Major + "." + v.Minor + "." + v.Build + "." + v.Revision),
                Item("console", new EasClientDeviceInformation().SystemProductName),
                Item("device_family", AnalyticsInfo.VersionInfo.DeviceFamily),
                Item("system", (os >> 48) + "." + ((os >> 32) & 0xffff) + "." + ((os >> 16) & 0xffff) + "." + (os & 0xffff)),
                "  \"processors\": " + Environment.ProcessorCount,
                "  \"memory_used_mb\": " + MemoryManager.AppMemoryUsage / 1048576,
                "  \"memory_limit_mb\": " + MemoryManager.AppMemoryUsageLimit / 1048576,
                "  \"uptime_s\": " + (long)(DateTime.UtcNow - Started).TotalSeconds
            };
            return "{\n" + string.Join(",\n", lines) + "\n}\n";
        }

        private static string Item(string name, string value)
        {
            var s = new StringBuilder();
            foreach (char c in value ?? "")
            {
                if (c == '"' || c == '\\') s.Append('\\').Append(c);
                else if (c < ' ') s.Append(' ');
                else s.Append(c);
            }
            return "  \"" + name + "\": \"" + s + "\"";
        }
    }
}
