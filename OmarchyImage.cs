using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace XboxVmHost
{
    // A problem to show to the person, in words that say what to do. Everything else is a mistake in the app.
    public sealed class OmarchyProblem : Exception { public OmarchyProblem(string text) : base(text) { } }

    // Downloads the Omarchy image in the pieces that guest/pieces.py made, and puts the disk together.
    // Several pieces at a time, because one connection is often much slower than the line. A piece is checked before a byte of it
    // goes to the disk, and noted once it is there, so the download goes on after the app was closed.
    // No Xbox classes in this file: it is tested on a computer.
    public sealed class OmarchyImage
    {
        private sealed class Item { public int Piece = -1; public string Name; public int Size; public string Sha; }

        public string Version = "";
        public long DiskSize;
        private int _pieceSize;
        private string _listSha;
        private readonly List<Item> _files = new List<Item>(), _pieces = new List<Item>();

        // Progress, read by the screen
        private long _done;
        public long Done { get { return Interlocked.Read(ref _done); } }
        public long Total { get; private set; }

        public int Connections = 12;
        public TimeSpan Silence = TimeSpan.FromSeconds(30);     // nothing arrives for so long: ask again
        public TimeSpan GiveUp = TimeSpan.FromMinutes(3);       // no connection brings anything for so long: tell the person

        private readonly HttpClient _http;
        private readonly string _url;
        private long _lastByte;                                 // Stopwatch time

        private OmarchyImage(HttpClient http, string url) { _http = http; _url = url; }

        public static HttpClient NewClient()
        {
            var http = new HttpClient(new HttpClientHandler { MaxConnectionsPerServer = 32 }) { Timeout = Timeout.InfiniteTimeSpan };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("XboxOmarchy");
            return http;
        }

        // url: the folder with the files, ending in "/". sha: of omarchy.list
        public static async Task<OmarchyImage> Load(HttpClient http, string url, string sha, CancellationToken stop, TimeSpan? giveUp = null)
        {
            var img = new OmarchyImage(http, url) { _listSha = sha };
            if (giveUp.HasValue) img.GiveUp = giveUp.Value;
            img.Heard();
            byte[] b = await img.Get(new Item { Name = "omarchy.list", Size = -1, Sha = sha }, stop).ConfigureAwait(false);
            img.Parse(Encoding.ASCII.GetString(b));
            return img;
        }

        private void Parse(string text)
        {
            string[] lines = text.Split('\n');
            if (lines[0].Trim() != "omarchy-image 1") throw new OmarchyProblem("This version of the app is too old for the Omarchy image. Install the new version.");
            foreach (string line in lines)
            {
                string[] w = line.Trim().Split(' ');
                if (w[0] == "version") Version = w[1];
                else if (w[0] == "disk") { DiskSize = long.Parse(w[1]); _pieceSize = int.Parse(w[2]); }
                else if (w[0] == "file") _files.Add(new Item { Name = w[1], Size = int.Parse(w[2]), Sha = w[3] });
                else if (w[0] == "piece") _pieces.Add(new Item { Piece = int.Parse(w[1]), Name = "disk-" + int.Parse(w[1]).ToString("000") + ".gz", Size = int.Parse(w[2]), Sha = w[3] });
            }
            foreach (Item i in _files) Total += i.Size;
            foreach (Item i in _pieces) Total += i.Size;
        }

        // The pieces that are on the disk already, from an earlier try. Notes of another image do not count.
        private HashSet<int> Noted(string part, string notes)
        {
            var have = new HashSet<int>();
            try
            {
                if (!File.Exists(part) || new FileInfo(part).Length != DiskSize || !File.Exists(notes)) return have;
                string[] lines = File.ReadAllText(notes).Split('\n');
                if (lines[0] != _listSha) return have;
                int n;
                for (int i = 1; i < lines.Length - 1; i++) if (int.TryParse(lines[i], out n)) have.Add(n);     // the last one may be cut off
            }
            catch (IOException) { have.Clear(); }
            return have;
        }

        // How much room the disk still needs at most
        public long BytesToWrite(string part, string notes) { return (long)(_pieces.Count - Noted(part, notes).Count) * _pieceSize; }

        // Fills "part" with the disk. Returns the boot files by name. newDisk makes an empty file of that size.
        public async Task<Dictionary<string, byte[]>> Download(string part, string notes, Action<string, long> newDisk, CancellationToken stop)
        {
            HashSet<int> have = Noted(part, notes);
            if (have.Count == 0)
            {
                File.Delete(notes);
                File.Delete(part);
                newDisk(part, DiskSize);
                File.WriteAllText(notes, _listSha + "\n");
            }
            else
            {
                // A note that was cut off must not run into the next one
                string t = File.ReadAllText(notes);
                if (!t.EndsWith("\n")) File.WriteAllText(notes, t.Substring(0, t.LastIndexOf('\n') + 1));
            }
            var todo = new Queue<Item>();
            foreach (Item i in _files) todo.Enqueue(i);
            _done = 0;
            foreach (Item i in _pieces) if (have.Contains(i.Piece)) _done += i.Size; else todo.Enqueue(i);

            var files = new Dictionary<string, byte[]>();
            var writing = new SemaphoreSlim(1);
            Heard();
            using (var cancel = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                Func<Task> worker = async () =>
                {
                    while (true)
                    {
                        Item it;
                        lock (todo) { if (todo.Count == 0) return; it = todo.Dequeue(); }
                        byte[] b = await Get(it, cancel.Token).ConfigureAwait(false);
                        if (it.Piece < 0) { lock (files) files[it.Name] = b; continue; }
                        // One at a time, so that not every connection holds an unpacked piece and the disk is written in order
                        await writing.WaitAsync(cancel.Token).ConfigureAwait(false);
                        try
                        {
                            Unpack(b, part, (long)it.Piece * _pieceSize);
                            File.AppendAllText(notes, it.Piece + "\n");
                        }
                        finally { writing.Release(); }
                        Heard();
                    }
                };
                var all = new List<Task>();
                for (int i = 0; i < Connections; i++) all.Add(Task.Run(worker));
                Exception first = null;
                while (all.Count > 0)
                {
                    Task t = await Task.WhenAny(all).ConfigureAwait(false);
                    all.Remove(t);
                    try { await t.ConfigureAwait(false); }
                    catch (Exception ex) { if (first == null) { first = ex; cancel.Cancel(); } }   // the others need not go on
                }
                stop.ThrowIfCancellationRequested();
                if (first != null) throw first is OmarchyProblem ? first : first is IOException ? new OmarchyProblem("The disk could not be written: " + first.Message) : first;
            }
            return files;
        }

        // Zeros are not written: the new disk has them already, and there they need no room.
        private void Unpack(byte[] packed, string part, long at)
        {
            var buf = new byte[64 * 1024];
            using (var gz = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
            using (var fs = new FileStream(part, FileMode.Open, FileAccess.Write, FileShare.Read, 1 << 20))
            {
                while (true)
                {
                    int n = 0, got;
                    while (n < buf.Length && (got = gz.Read(buf, n, buf.Length - n)) > 0) n += got;
                    if (n == 0) break;
                    int k = 0;
                    while (k < n && buf[k] == 0) k++;
                    if (k < n) { fs.Position = at; fs.Write(buf, 0, n); }
                    at += n;
                }
                fs.Flush(true);
            }
        }

        private void Heard() { Interlocked.Exchange(ref _lastByte, Stopwatch.GetTimestamp()); }
        private bool Quiet() { return (Stopwatch.GetTimestamp() - Interlocked.Read(ref _lastByte)) / (double)Stopwatch.Frequency > GiveUp.TotalSeconds; }

        // One file, checked. A lost connection goes on where it stopped.
        private async Task<byte[]> Get(Item it, CancellationToken stop)
        {
            byte[] b = it.Size >= 0 ? new byte[it.Size] : null;
            int have = 0, damaged = 0, wait = 1;
            string why = "";
            while (true)
            {
                stop.ThrowIfCancellationRequested();
                int before = have;
                try
                {
                    using (var req = new HttpRequestMessage(HttpMethod.Get, _url + it.Name))
                    using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
                    {
                        req.Version = new Version(1, 1);        // a connection of its own for every piece
                        if (have > 0) req.Headers.Range = new RangeHeaderValue(have, null);
                        limit.CancelAfter(Silence);
                        using (HttpResponseMessage r = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false))
                        {
                            if (r.StatusCode == HttpStatusCode.NotFound) throw new OmarchyProblem("The Omarchy image is not on the server any more (" + it.Name + "). Install the new version of the app.");
                            r.EnsureSuccessStatusCode();
                            if (have > 0 && r.StatusCode != HttpStatusCode.PartialContent) { Interlocked.Add(ref _done, -have); have = 0; before = 0; }
                            if (b == null)
                            {
                                long len = r.Content.Headers.ContentLength ?? 1 << 20;
                                if (len > 1 << 20) throw new OmarchyProblem("The list of the Omarchy image is not what it should be.");
                                b = await r.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                                have = b.Length;
                            }
                            else
                                using (Stream s = await r.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                    while (have < b.Length)
                                    {
                                        limit.CancelAfter(Silence);
                                        int n = await s.ReadAsync(b, have, Math.Min(128 * 1024, b.Length - have), limit.Token).ConfigureAwait(false);
                                        if (n == 0) throw new HttpRequestException("the connection was closed");
                                        have += n;
                                        Interlocked.Add(ref _done, n);
                                        Heard();
                                    }
                        }
                    }
                    using (var h = SHA256.Create())
                        if (BitConverter.ToString(h.ComputeHash(b, 0, have)).Replace("-", "").ToLowerInvariant() == it.Sha) return b;
                    if (it.Size >= 0) Interlocked.Add(ref _done, -have); else b = null;
                    have = 0;
                    if (++damaged == 3) throw new OmarchyProblem("The download arrives damaged (" + it.Name + "). Try again later.");
                    continue;
                }
                catch (OmarchyProblem) { throw; }
                catch (Exception ex)
                {
                    stop.ThrowIfCancellationRequested();
                    why = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                }
                if (Quiet()) throw new OmarchyProblem("No connection to the internet, or the server does not answer (" + why + ").");
                wait = have > before ? 1 : Math.Min(wait * 2, 15);
                await Task.Delay(TimeSpan.FromSeconds(wait), stop).ConfigureAwait(false);
            }
        }
    }
}
