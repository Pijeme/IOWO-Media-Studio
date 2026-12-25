using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Iowo {
    internal sealed class VoiceWhisperResult {
        public string Text { get; set; }
        public string RawText { get; set; }
        public long ElapsedMs { get; set; }
    }

    internal sealed class VoiceHardwareInfo {
        public int CpuCores { get; set; }
        public double RamGb { get; set; }
        public bool HasNvidiaGpu { get; set; }
        public string GpuName { get; set; }
        public string DriverVersion { get; set; }
        public double DriverMajor { get; set; }
        public int VramMb { get; set; }
        public bool CudaDriverReady { get; set; }
        public string RecommendedEngine { get; set; }
        public string RecommendedModel { get; set; }
        public string RecommendationNote { get; set; }
    }

    internal sealed class VoiceWhisperHost : IDisposable {
        private readonly string voiceRoot;
        private readonly object sync = new object();
        private Process proc;
        private int port;
        private string loadedModel;
        private bool loadedUseGpu;
        private string cudaWarning;
        private bool disposed;

        // Primary hosting on your own 100 GB website; automatic fallback to official GitHub / Hugging Face mirrors.
        public const string PrimaryAssetBaseUrl = "https://iowod4tool.coresite.pro/downloads/media-studio/voice/";

        private static readonly Dictionary<string, string> FallbackUrls = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "whisper-bin-x64.zip", "https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip" },
            { "whisper-bin-win-cuda-12.4.0-x64.zip", "https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-win-cuda-12.4.0-x64.zip" },
            { "ggml-base-q5_1.bin", "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base-q5_1.bin" },
            { "ggml-small-q5_1.bin", "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small-q5_1.bin" },
            { "ggml-large-v3-turbo-q5_0.bin", "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q5_0.bin" }
        };

        public const string DefaultBiblePrompt =
            "Genesis, Exodus, Joshua, Psalms, Salmo, Mga Awit, Proverbs, Kawikaan, Panultihon, Isaiah, Jeremiah, Jeremias, " +
            "Matthew, Mateo, Mark, Marcos, Luke, Lucas, John, Juan, Acts, Mga Gawa, Mga Buhat, " +
            "Romans, Roma, 1 Corinthians, 2 Corinthians, Corinto, Galatians, Ephesians, Efeso, Philippians, Filipos, " +
            "Colossians, Thessalonians, 1 Timothy, 2 Timothy, Hebrews, James, Santiago, 1 Peter, 2 Peter, Pedro, Revelation, Pahayag, Pinadayag. " +
            "chapter, verse, sa verse, kapitulo, kabanata, bersikulo, talata, uno, dos, tres, kwatro, singko, sais, syete, otso, nwebe, dyes, disisais, bente. " +
            "Atong abrihan atong Bibliya, Buksan natin ang Bibliya, In Tagalog, sa Tagalog, in Cebuano, sa Cebuano, sa Bisaya, in English, NIV.";

        private static readonly Regex NoiseBracketRegex = new Regex(@"^\s*(\[[^\]]*\]|\([^\)]*\)|\*[^\*]*\*|\.+|,|\s)+\s*$", RegexOptions.Compiled);
        private static readonly HashSet<string> CommonHallucinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "thank you", "thank you.", "thanks for watching", "thanks for watching.", "thanks for watching!",
            "thank you for watching", "thank you for watching.", "subtitles by", "bye.", "bye", "you", "you.",
            "mbc", "amara.org", "salamat.", "salamat"
        };

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        public VoiceWhisperHost(string voiceBaseDir) {
            voiceRoot = voiceBaseDir;
            Directory.CreateDirectory(voiceRoot);
            Directory.CreateDirectory(ModelsDir);
        }

        public string ModelsDir { get { return Path.Combine(voiceRoot, "models"); } }
        public string CpuDir { get { return Path.Combine(voiceRoot, "whisper"); } }
        public string CudaDir { get { return Path.Combine(voiceRoot, "whisper-cuda"); } }

        private static string FindServerIn(string dir) {
            if (String.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return null;
            string direct = Path.Combine(dir, "whisper-server.exe");
            if (File.Exists(direct)) return direct;
            string rel = Path.Combine(dir, "Release", "whisper-server.exe");
            if (File.Exists(rel)) return rel;
            try {
                var all = Directory.GetFiles(dir, "whisper-server.exe", SearchOption.AllDirectories);
                if (all.Length > 0) return all[0];
            } catch { }
            return null;
        }

        public string CpuServerExe { get { return FindServerIn(CpuDir); } }
        public string CudaServerExe { get { return FindServerIn(CudaDir); } }
        public bool IsCpuInstalled { get { return !String.IsNullOrEmpty(CpuServerExe); } }
        public bool IsCudaInstalled { get { return !String.IsNullOrEmpty(CudaServerExe); } }
        public int Port { get { lock (sync) { return port; } } }
        public string LoadedModel { get { lock (sync) { return loadedModel; } } }
        public bool LoadedUseGpu { get { lock (sync) { return loadedUseGpu; } } }
        public string ActiveEngine { get { lock (sync) { return loadedUseGpu ? "cuda" : "cpu"; } } }
        public string CudaWarning { get { lock (sync) { return cudaWarning; } } }
        public bool IsRunning { get { lock (sync) { return proc != null && !proc.HasExited; } } }

        public static VoiceHardwareInfo ProbeHardware() {
            var info = new VoiceHardwareInfo {
                CpuCores = Environment.ProcessorCount,
                RamGb = 8,
                GpuName = "",
                DriverVersion = ""
            };
            try {
                var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                if (GlobalMemoryStatusEx(ref mem))
                    info.RamGb = Math.Round(mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0), 1);
            } catch { }

            try {
                var psi = new ProcessStartInfo {
                    FileName = "nvidia-smi",
                    Arguments = "--query-gpu=name,driver_version,memory.total --format=csv,noheader,nounits",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi)) {
                    if (p != null && p.WaitForExit(3000)) {
                        string line = (p.StandardOutput.ReadLine() ?? "").Trim();
                        if (!String.IsNullOrWhiteSpace(line)) {
                            var parts = line.Split(',');
                            if (parts.Length >= 3) {
                                info.HasNvidiaGpu = true;
                                info.GpuName = parts[0].Trim();
                                info.DriverVersion = parts[1].Trim();
                                int vram;
                                if (Int32.TryParse(parts[2].Trim(), out vram)) info.VramMb = vram;
                                double maj;
                                if (Double.TryParse(info.DriverVersion, NumberStyles.Float, CultureInfo.InvariantCulture, out maj))
                                    info.DriverMajor = maj;
                                info.CudaDriverReady = info.DriverMajor >= 550.0 && info.VramMb >= 3500;
                            }
                        }
                    }
                }
            } catch { }

            if (info.HasNvidiaGpu && info.CudaDriverReady) {
                info.RecommendedEngine = "cuda";
                info.RecommendedModel = "ggml-large-v3-turbo-q5_0.bin";
                info.RecommendationNote = String.Format(
                    "NVIDIA {0} ({1} MB VRAM, driver {2}) detected. Recommended: GPU RTX CUDA + large-v3-turbo (~0.8s, best EN/Tagalog/Cebuano accuracy, frees your CPU for streaming).",
                    info.GpuName, info.VramMb, info.DriverVersion);
            } else if (info.HasNvidiaGpu && !info.CudaDriverReady) {
                info.RecommendedEngine = "cpu";
                info.RecommendedModel = info.CpuCores >= 6 ? "ggml-small-q5_1.bin" : "ggml-base-q5_1.bin";
                info.RecommendationNote = String.Format(
                    "NVIDIA {0} found, but driver {1} is below 550 (CUDA 12.4). Update your NVIDIA driver to unlock RTX GPU mode, or start with CPU Only + {2}.",
                    info.GpuName, info.DriverVersion, info.RecommendedModel);
            } else if (info.CpuCores >= 8 && info.RamGb >= 8) {
                info.RecommendedEngine = "cpu";
                info.RecommendedModel = "ggml-small-q5_1.bin";
                info.RecommendationNote = String.Format(
                    "{0}-thread CPU ({1} GB RAM). Recommended: CPU Only + small-q5_1 (~1.4s, good EN/Tagalog/Cebuano accuracy).",
                    info.CpuCores, info.RamGb);
            } else {
                info.RecommendedEngine = "cpu";
                info.RecommendedModel = "ggml-base-q5_1.bin";
                info.RecommendationNote = String.Format(
                    "{0}-thread CPU ({1} GB RAM). Recommended: CPU Only + base-q5_1 (lightweight). Run the suitability test before using live.",
                    info.CpuCores, info.RamGb);
            }
            return info;
        }

        private static int FindFreePort(int preferred) {
            for (int p = preferred; p < preferred + 40; p++) {
                try {
                    var listener = new TcpListener(IPAddress.Loopback, p);
                    listener.Start();
                    listener.Stop();
                    return p;
                } catch { }
            }
            var any = new TcpListener(IPAddress.Loopback, 0);
            any.Start();
            int chosen = ((IPEndPoint)any.LocalEndpoint).Port;
            any.Stop();
            return chosen;
        }

        public void EnsureStarted(string modelPath, bool useGpu, Action<string> onLog = null) {
            if (String.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
                throw new FileNotFoundException("Voice model not installed: " + Path.GetFileName(modelPath ?? ""));

            string chosenExe = useGpu ? CudaServerExe : CpuServerExe;
            if (String.IsNullOrEmpty(chosenExe) || !File.Exists(chosenExe))
                throw new FileNotFoundException((useGpu ? "RTX CUDA" : "CPU") + " voice engine is not installed yet.");

            lock (sync) {
                if (proc != null && !proc.HasExited &&
                    loadedUseGpu == useGpu &&
                    String.Equals(loadedModel, modelPath, StringComparison.OrdinalIgnoreCase))
                    return;
                StopLocked();

                port = FindFreePort(8190);
                int threads = useGpu ? 4 : Math.Max(4, Math.Min(8, Environment.ProcessorCount / 2));
                string extraFlags = useGpu
                    ? "-bo 1 -nf -nt -sns -mc 0"
                    : "-bo 1 -nf -nt -sns -mc 0 -ac 384 -ng";
                var psi = new ProcessStartInfo {
                    FileName = chosenExe,
                    Arguments = String.Format("--host 127.0.0.1 --port {0} -m \"{1}\" -t {2} {3}", port, modelPath, threads, extraFlags),
                    WorkingDirectory = Path.GetDirectoryName(chosenExe),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
                cudaWarning = null;
                p.OutputDataReceived += (s, e) => { if (!String.IsNullOrEmpty(e.Data) && onLog != null) onLog(e.Data); };
                p.ErrorDataReceived += (s, e) => {
                    if (String.IsNullOrEmpty(e.Data)) return;
                    if (e.Data.IndexOf("failed to initialize CUDA", StringComparison.OrdinalIgnoreCase) >= 0) {
                        cudaWarning = "CUDA fell back to CPU (" + e.Data.Trim() + "). Update NVIDIA driver to 550+ or switch to CPU Only.";
                    }
                    if (onLog != null) onLog(e.Data);
                };
                p.Start();
                try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();

                proc = p;
                loadedModel = modelPath;
                loadedUseGpu = useGpu;
            }

            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 35000) {
                if (!IsRunning)
                    throw new InvalidOperationException("Voice engine exited unexpectedly while loading the model.");
                try {
                    using (var client = new TcpClient()) {
                        var ar = client.BeginConnect(IPAddress.Loopback, port, null, null);
                        if (ar.AsyncWaitHandle.WaitOne(250) && client.Connected) {
                            client.EndConnect(ar);
                            Thread.Sleep(150);
                            return;
                        }
                    }
                } catch { }
                Thread.Sleep(150);
            }
            Stop();
            throw new TimeoutException("Timed out waiting for voice engine to start.");
        }

        public VoiceWhisperResult TranscribeWav(byte[] wavBytes, string language = "auto", string prompt = null) {
            int activePort;
            lock (sync) {
                if (proc == null || proc.HasExited)
                    throw new InvalidOperationException("Voice engine is not running.");
                activePort = port;
            }

            string boundary = "----IowoStudioVoice" + Guid.NewGuid().ToString("N");
            var body = new MemoryStream();
            Action<string, string> addField = (name, value) => {
                byte[] header = Encoding.UTF8.GetBytes(
                    "--" + boundary + "\r\n" +
                    "Content-Disposition: form-data; name=\"" + name + "\"\r\n\r\n" +
                    (value ?? "") + "\r\n");
                body.Write(header, 0, header.Length);
            };

            addField("temperature", "0.0");
            addField("response_format", "json");
            if (!String.IsNullOrWhiteSpace(language)) addField("language", language.Trim());
            if (!String.IsNullOrWhiteSpace(prompt)) addField("prompt", prompt);

            byte[] fileHeader = Encoding.UTF8.GetBytes(
                "--" + boundary + "\r\n" +
                "Content-Disposition: form-data; name=\"file\"; filename=\"chunk.wav\"\r\n" +
                "Content-Type: audio/wav\r\n\r\n");
            body.Write(fileHeader, 0, fileHeader.Length);
            body.Write(wavBytes, 0, wavBytes.Length);
            byte[] footer = Encoding.UTF8.GetBytes("\r\n--" + boundary + "--\r\n");
            body.Write(footer, 0, footer.Length);
            byte[] payload = body.ToArray();

            var sw = Stopwatch.StartNew();
            var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + activePort + "/inference");
            req.Method = "POST";
            req.ContentType = "multipart/form-data; boundary=" + boundary;
            req.ContentLength = payload.Length;
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;

            using (var reqStream = req.GetRequestStream()) reqStream.Write(payload, 0, payload.Length);

            string responseText;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) {
                responseText = reader.ReadToEnd();
            }
            sw.Stop();

            string raw = "";
            try {
                var js = new JavaScriptSerializer();
                var dict = js.DeserializeObject(responseText) as Dictionary<string, object>;
                if (dict != null && dict.ContainsKey("text") && dict["text"] != null)
                    raw = Convert.ToString(dict["text"]).Trim();
            } catch {
                raw = responseText.Trim();
            }

            return new VoiceWhisperResult { RawText = raw, Text = CleanTranscript(raw), ElapsedMs = sw.ElapsedMilliseconds };
        }

        public static string CleanTranscript(string raw) {
            if (String.IsNullOrWhiteSpace(raw)) return "";
            string s = Regex.Replace(raw, @"\[[^\]]*\]|\([^\)]*\)", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            if (String.IsNullOrWhiteSpace(s)) return "";
            if (NoiseBracketRegex.IsMatch(raw)) return "";
            if (CommonHallucinations.Contains(s)) return "";
            return s;
        }

        public void DownloadAsset(string fileName, Action<int, string> onProgress, CancellationToken token) {
            if (!FallbackUrls.ContainsKey(fileName))
                throw new ArgumentException("Unknown voice package: " + fileName);

            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

            bool isZip = fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
            string targetFile = isZip
                ? Path.Combine(voiceRoot, fileName)
                : Path.Combine(ModelsDir, fileName);
            string partFile = targetFile + ".part";

            var urls = new[] { PrimaryAssetBaseUrl + fileName, FallbackUrls[fileName] };
            Exception lastErr = null;
            bool downloaded = false;

            foreach (string url in urls) {
                token.ThrowIfCancellationRequested();
                try {
                    string sourceLabel = url.StartsWith(PrimaryAssetBaseUrl, StringComparison.OrdinalIgnoreCase)
                        ? "IOWO Website"
                        : "Official Mirror";
                    if (onProgress != null) onProgress(0, "Downloading " + fileName + " from " + sourceLabel + "…");

                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.UserAgent = "IOWO-Media-Studio";
                    req.AllowAutoRedirect = true;
                    req.Timeout = 30000;
                    req.ReadWriteTimeout = 30000;

                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var stream = resp.GetResponseStream())
                    using (var fs = new FileStream(partFile, FileMode.Create, FileAccess.Write, FileShare.None)) {
                        long total = resp.ContentLength;
                        var buf = new byte[65536];
                        long readTotal = 0;
                        int lastPct = -1;
                        int n;
                        while ((n = stream.Read(buf, 0, buf.Length)) > 0) {
                            token.ThrowIfCancellationRequested();
                            fs.Write(buf, 0, n);
                            readTotal += n;
                            if (total > 0) {
                                int pct = (int)Math.Min(99, (readTotal * 100L) / total);
                                if (pct != lastPct) {
                                    lastPct = pct;
                                    if (onProgress != null)
                                        onProgress(pct, String.Format("Downloading {0} ({1}% · {2:0.0} / {3:0.0} MB)…", fileName, pct, readTotal / 1048576.0, total / 1048576.0));
                                }
                            }
                        }
                    }

                    if (File.Exists(targetFile)) File.Delete(targetFile);
                    File.Move(partFile, targetFile);
                    downloaded = true;
                    break;
                } catch (OperationCanceledException) {
                    try { if (File.Exists(partFile)) File.Delete(partFile); } catch { }
                    throw;
                } catch (Exception ex) {
                    lastErr = ex;
                    try { if (File.Exists(partFile)) File.Delete(partFile); } catch { }
                }
            }

            if (!downloaded)
                throw new IOException("Could not download " + fileName + ": " + (lastErr != null ? lastErr.Message : "Unknown error"));

            if (isZip) {
                string destDir = fileName.IndexOf("cuda", StringComparison.OrdinalIgnoreCase) >= 0 ? CudaDir : CpuDir;
                if (onProgress != null) onProgress(95, "Extracting " + fileName + "…");
                Stop();
                if (Directory.Exists(destDir)) {
                    try { Directory.Delete(destDir, true); } catch { }
                }
                Directory.CreateDirectory(destDir);
                ZipFile.ExtractToDirectory(targetFile, destDir);
                try { File.Delete(targetFile); } catch { }
            }
            if (onProgress != null) onProgress(100, "Installed " + fileName);
        }

        private void StopLocked() {
            if (proc != null) {
                try {
                    if (!proc.HasExited) {
                        proc.Kill();
                        proc.WaitForExit(2000);
                    }
                } catch { }
                try { proc.Dispose(); } catch { }
                proc = null;
                loadedModel = null;
                port = 0;
            }
        }

        public void Stop() { lock (sync) { StopLocked(); } }
        public void Dispose() { if (disposed) return; disposed = true; Stop(); }
    }
}
