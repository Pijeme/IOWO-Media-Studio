using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Iowo {
    internal sealed partial class StudioForm {
        private VoiceWhisperHost voiceWhisper;
        private VoiceMicCapture voiceMic;
        private BlockingCollection<VoiceSpeechChunkEventArgs> voiceQueue;
        private CancellationTokenSource voiceWorkerCts;
        private CancellationTokenSource voiceDownloadCts;
        private bool voiceListening;
        private string voiceLanguage = "auto";
        private string voiceActiveModel = "";
        private string voiceActiveEngine = "cpu";
        private string voiceActiveScope = "sermon"; // "sermon" | "song"
        private volatile string voiceCustomPrompt = "";
        private readonly object voiceInitLock = new object();

        private void PostVoice(object value) {
            if (closing || IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired) {
                try { BeginInvoke((Action)(() => PostVoice(value))); } catch { }
                return;
            }
            try { Post(value); } catch { }
        }

        private void EnsureVoiceInitialized() {
            lock (voiceInitLock) {
                if (voiceWhisper != null) return;
                string voiceDir = Path.Combine(root, ".state", "voice");
                voiceWhisper = new VoiceWhisperHost(voiceDir);
                voiceMic = new VoiceMicCapture();
                voiceQueue = new BlockingCollection<VoiceSpeechChunkEventArgs>(8);
                voiceWorkerCts = new CancellationTokenSource();

                voiceMic.LevelChanged += (s, e) => {
                    PostVoice(new { type = "voiceLevel", rms = Math.Round(e.Rms, 4), speaking = e.Speaking, queueDepth = voiceQueue.Count });
                };
                voiceMic.DeviceLost += (s, e) => {
                    voiceListening = false;
                    PostVoice(new {
                        type = "voiceDeviceLost",
                        deviceId = e.DeviceId,
                        deviceName = e.DeviceName,
                        reason = e.Reason,
                        mics = VoiceMicCapture.ListDevices()
                    });
                };
                voiceMic.SpeechChunkReady += (s, e) => {
                    if (!voiceListening) return;
                    if (voiceQueue.Count >= 4) {
                        VoiceSpeechChunkEventArgs dropped;
                        if (voiceQueue.TryTake(out dropped))
                            PostVoice(new { type = "voiceDropped", droppedSec = Math.Round(dropped.DurationSeconds, 2) });
                    }
                    voiceQueue.TryAdd(e);
                };

                Task.Run(() => VoiceWorkerLoop(voiceWorkerCts.Token));
            }
        }

        private void VoiceWorkerLoop(CancellationToken token) {
            try {
                foreach (var chunk in voiceQueue.GetConsumingEnumerable(token)) {
                    if (token.IsCancellationRequested || !voiceListening) continue;
                    try {
                        if (!voiceWhisper.IsRunning && !String.IsNullOrEmpty(voiceActiveModel)) {
                            // Auto-restart watchdog if whisper-server hiccupped mid-sermon
                            voiceWhisper.EnsureStarted(voiceActiveModel, voiceActiveEngine == "cuda");
                        }
                        string prompt = !String.IsNullOrWhiteSpace(voiceCustomPrompt)
                            ? voiceCustomPrompt
                            : VoiceWhisperHost.DefaultBiblePrompt;
                        var res = voiceWhisper.TranscribeWav(chunk.WavBytes, voiceLanguage, prompt);
                        if (!String.IsNullOrWhiteSpace(res.Text)) {
                            // Only emit ephemeral text for in-memory Bible/Lyrics matching; never persisted.
                            PostVoice(new {
                                type = "voiceUtterance",
                                scope = voiceActiveScope,
                                text = res.Text,
                                elapsedMs = res.ElapsedMs,
                                audioSec = Math.Round(chunk.DurationSeconds, 2)
                            });
                        }
                    } catch (Exception ex) {
                        PostVoice(new { type = "voiceError", message = ex.Message });
                    }
                }
            } catch (OperationCanceledException) { }
        }

        private void DisposeVoice() {
            voiceListening = false;
            try { if (audioEngine != null) audioEngine.SetVoiceTap("", null); } catch { }
            try { if (voiceDownloadCts != null) voiceDownloadCts.Cancel(); } catch { }
            try { if (voiceWorkerCts != null) voiceWorkerCts.Cancel(); } catch { }
            try { if (voiceMic != null) voiceMic.Dispose(); } catch { }
            try { if (voiceWhisper != null) voiceWhisper.Dispose(); } catch { }
            try { if (voiceQueue != null) voiceQueue.CompleteAdding(); } catch { }
        }

        private object VoiceStatusPayload() {
            EnsureVoiceInitialized();
            var models = Directory.Exists(voiceWhisper.ModelsDir)
                ? Directory.GetFiles(voiceWhisper.ModelsDir, "*.bin")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(fi => fi.Length)
                    .Select(fi => new { file = fi.Name, sizeMb = Math.Round(fi.Length / 1048576.0, 1) })
                    .ToArray()
                : new object[0];
            return new {
                cpuInstalled = voiceWhisper.IsCpuInstalled,
                cudaInstalled = voiceWhisper.IsCudaInstalled,
                models,
                mics = VoiceMicCapture.ListDevices(),
                mixerSources = audioEngine != null ? audioEngine.VoiceMixerSources() : null,
                hardware = VoiceWhisperHost.ProbeHardware(),
                listening = voiceListening,
                scope = voiceActiveScope,
                deviceId = voiceMic.ActiveDeviceId,
                deviceName = voiceMic.ActiveDeviceName,
                engine = voiceActiveEngine,
                model = Path.GetFileName(voiceActiveModel ?? "")
            };
        }

        private void StartVoiceInputSource(string deviceId, string deviceLabel, bool previewOnly) {
            if (audioEngine != null) audioEngine.SetVoiceTap("", null);
            if (!String.IsNullOrEmpty(deviceId) && deviceId.StartsWith("studio:", StringComparison.OrdinalIgnoreCase)) {
                var eng = Audio();
                string tapTarget = deviceId.Substring(7); // "media" | "master" | "group:<id>"
                string label = !String.IsNullOrWhiteSpace(deviceLabel) ? deviceLabel : ("Studio · " + tapTarget);
                voiceMic.StartExternal(deviceId, label, previewOnly);
                eng.SetVoiceTap(tapTarget, (mono, sr) => voiceMic.FeedExternalMono(mono, sr));
            } else {
                string realId = (!String.IsNullOrEmpty(deviceId) && deviceId.StartsWith("mic:", StringComparison.OrdinalIgnoreCase))
                    ? deviceId.Substring(4)
                    : deviceId;
                voiceMic.Start(realId, previewOnly);
            }
        }

        private async Task<bool> HandleVoiceMessage(Dictionary<string, object> message) {
            string type = Json.Text(message, "type");
            if (!type.StartsWith("voice", StringComparison.Ordinal)) return false;
            string requestId = Json.Text(message, "requestId");

            try {
                EnsureVoiceInitialized();
                switch (type) {
                    case "voiceStatus": {
                        var status = await Task.Run(() => VoiceStatusPayload());
                        if (!closing) Post(new { type = "voiceStatus", requestId, ok = true, data = status });
                        return true;
                    }
                    case "voiceMics": {
                        var mics = await Task.Run(() => VoiceMicCapture.ListDevices());
                        var mixerSources = audioEngine != null ? audioEngine.VoiceMixerSources() : null;
                        if (!closing) Post(new { type = "voiceMics", requestId, ok = true, mics, mixerSources });
                        return true;
                    }
                    case "voiceGetSetlistSongs": {
                        var rawIds = message.ContainsKey("ids") ? message["ids"] as System.Collections.IEnumerable : null;
                        var ids = new List<string>();
                        if (rawIds != null) {
                            foreach (var item in rawIds) {
                                string sid = item != null ? item.ToString().Trim() : "";
                                if (!String.IsNullOrEmpty(sid) && !ids.Contains(sid) && ids.Count < 40) ids.Add(sid);
                            }
                        }
                        var loaded = await Task.Run(() => {
                            var lib = Songs();
                            var list = new List<object>();
                            foreach (var sid in ids) {
                                try {
                                    var s = lib.Get(sid);
                                    if (s != null) list.Add(s);
                                } catch { }
                            }
                            return list.ToArray();
                        });
                        if (!closing) Post(new { type = "voiceGetSetlistSongs", requestId, ok = true, songs = loaded });
                        return true;
                    }
                    case "voicePreviewMic": {
                        string deviceId = Json.Text(message, "deviceId");
                        string deviceLabel = Json.Text(message, "deviceLabel");
                        await Task.Run(() => { if (!voiceListening) StartVoiceInputSource(deviceId, deviceLabel, true); });
                        if (!closing) Post(new { type = "voicePreviewMic", requestId, ok = true });
                        return true;
                    }
                    case "voiceStopPreview": {
                        await Task.Run(() => {
                            if (!voiceListening) {
                                if (audioEngine != null) audioEngine.SetVoiceTap("", null);
                                voiceMic.Stop();
                            }
                        });
                        if (!closing) Post(new { type = "voiceStopPreview", requestId, ok = true });
                        return true;
                    }
                    case "voiceDownload": {
                        string engine = Json.Text(message, "engine");
                        string model = Json.Text(message, "model");
                        if (voiceDownloadCts != null) { try { voiceDownloadCts.Cancel(); } catch { } }
                        voiceDownloadCts = new CancellationTokenSource();
                        var token = voiceDownloadCts.Token;

                        await Task.Run(() => {
                            if (engine == "cuda" && !voiceWhisper.IsCudaInstalled) {
                                voiceWhisper.DownloadAsset("whisper-bin-win-cuda-12.4.0-x64.zip", (pct, msg) => {
                                    PostVoice(new { type = "voiceDownloadProgress", percent = pct, message = msg });
                                }, token);
                            } else if (engine != "cuda" && !voiceWhisper.IsCpuInstalled) {
                                voiceWhisper.DownloadAsset("whisper-bin-x64.zip", (pct, msg) => {
                                    PostVoice(new { type = "voiceDownloadProgress", percent = pct, message = msg });
                                }, token);
                            }
                            if (!String.IsNullOrWhiteSpace(model)) {
                                string modelPath = Path.Combine(voiceWhisper.ModelsDir, model);
                                if (!File.Exists(modelPath)) {
                                    voiceWhisper.DownloadAsset(model, (pct, msg) => {
                                        PostVoice(new { type = "voiceDownloadProgress", percent = pct, message = msg });
                                    }, token);
                                }
                            }
                        }, token);

                        var updated = await Task.Run(() => VoiceStatusPayload());
                        if (!closing) Post(new { type = "voiceDownload", requestId, ok = true, data = updated });
                        return true;
                    }
                    case "voiceDownloadPackages": {
                        var list = new List<string>();
                        if (message.ContainsKey("files")) {
                            var arr = message["files"] as System.Collections.IEnumerable;
                            if (arr != null) {
                                foreach (var item in arr) {
                                    string name = Convert.ToString(item ?? "").Trim();
                                    if (!String.IsNullOrEmpty(name)) list.Add(name);
                                }
                            }
                        }
                        if (voiceDownloadCts != null) { try { voiceDownloadCts.Cancel(); } catch { } }
                        voiceDownloadCts = new CancellationTokenSource();
                        var token = voiceDownloadCts.Token;

                        await Task.Run(() => {
                            int idx = 0;
                            foreach (string fileName in list) {
                                idx++;
                                bool already =
                                    (fileName.Equals("whisper-bin-x64.zip", StringComparison.OrdinalIgnoreCase) && voiceWhisper.IsCpuInstalled) ||
                                    (fileName.Equals("whisper-bin-win-cuda-12.4.0-x64.zip", StringComparison.OrdinalIgnoreCase) && voiceWhisper.IsCudaInstalled) ||
                                    (fileName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(voiceWhisper.ModelsDir, fileName)));
                                if (already) continue;
                                int curIdx = idx, totalCount = list.Count;
                                voiceWhisper.DownloadAsset(fileName, (pct, msg) => {
                                    PostVoice(new {
                                        type = "voiceDownloadProgress",
                                        percent = pct,
                                        message = String.Format("[{0}/{1}] {2}", curIdx, totalCount, msg)
                                    });
                                }, token);
                            }
                        }, token);

                        var updated = await Task.Run(() => VoiceStatusPayload());
                        if (!closing) Post(new { type = "voiceDownloadPackages", requestId, ok = true, data = updated });
                        return true;
                    }
                    case "voiceBenchmark": {
                        string engine = Json.Text(message, "engine");
                        string model = Json.Text(message, "model");
                        bool useGpu = String.Equals(engine, "cuda", StringComparison.OrdinalIgnoreCase);
                        string modelPath = Path.Combine(voiceWhisper.ModelsDir, model);

                        var bench = await Task.Run(() => {
                            voiceWhisper.EnsureStarted(modelPath, useGpu);
                            var wav = VoiceMicCapture.EncodeWav16kMono(new float[16000 * 2]);
                            var r1 = voiceWhisper.TranscribeWav(wav, "auto", VoiceWhisperHost.DefaultBiblePrompt);
                            var r2 = voiceWhisper.TranscribeWav(wav, "auto", VoiceWhisperHost.DefaultBiblePrompt);
                            string verdict = r2.ElapsedMs <= 1600 ? "great" : r2.ElapsedMs <= 3400 ? "moderate" : "slow";
                            string summary = verdict == "great"
                                ? String.Format("Great fit ({0} ms). Instant Auto-Show is recommended.", r2.ElapsedMs)
                                : verdict == "moderate"
                                    ? String.Format("Moderate speed ({0} ms). 1-Click Suggest mode is recommended while streaming.", r2.ElapsedMs)
                                    : String.Format("Slow on this laptop ({0} ms). Try a lighter model or keep Voice Detection off during live streaming.", r2.ElapsedMs);
                            return new {
                                warmupMs = r1.ElapsedMs,
                                steadyMs = r2.ElapsedMs,
                                verdict,
                                summary,
                                cudaWarning = voiceWhisper.CudaWarning ?? ""
                            };
                        });
                        if (!closing) Post(new { type = "voiceBenchmark", requestId, ok = true, data = bench });
                        return true;
                    }
                    case "voiceStart": {
                        string deviceId = Json.Text(message, "deviceId");
                        string deviceLabel = Json.Text(message, "deviceLabel");
                        string engine = Json.Text(message, "engine");
                        string model = Json.Text(message, "model");
                        string lang = Json.Text(message, "language");
                        string scope = Json.Text(message, "scope");
                        string prompt = Json.Text(message, "prompt");
                        double vad = message.ContainsKey("vadThreshold") ? Convert.ToDouble(message["vadThreshold"]) : 0.012;
                        bool useGpu = String.Equals(engine, "cuda", StringComparison.OrdinalIgnoreCase);
                        string modelPath = Path.Combine(voiceWhisper.ModelsDir, model);

                        voiceLanguage = String.IsNullOrWhiteSpace(lang) ? "auto" : lang;
                        voiceActiveEngine = useGpu ? "cuda" : "cpu";
                        voiceActiveModel = modelPath;
                        voiceActiveScope = String.Equals(scope, "song", StringComparison.OrdinalIgnoreCase) ? "song" : "sermon";
                        voiceCustomPrompt = prompt ?? "";
                        voiceMic.VadThreshold = (float)vad;
                        voiceMic.MaxChunkMs = voiceActiveScope == "song" ? 1800 : 5500;

                        await Task.Run(() => {
                            voiceWhisper.EnsureStarted(modelPath, useGpu);
                            VoiceSpeechChunkEventArgs junk;
                            while (voiceQueue.TryTake(out junk)) { }
                            voiceListening = true;
                            StartVoiceInputSource(deviceId, deviceLabel, false);
                        });

                        if (!closing) {
                            if (useGpu && !String.IsNullOrEmpty(voiceWhisper.CudaWarning))
                                Post(new { type = "voiceError", message = voiceWhisper.CudaWarning });
                            Post(new {
                                type = "voiceStart",
                                requestId,
                                ok = true,
                                scope = voiceActiveScope,
                                deviceId = voiceMic.ActiveDeviceId,
                                deviceName = voiceMic.ActiveDeviceName,
                                engine = voiceActiveEngine,
                                model = Path.GetFileName(modelPath)
                            });
                        }
                        return true;
                    }
                    case "voiceSetPrompt": {
                        voiceCustomPrompt = Json.Text(message, "prompt") ?? "";
                        if (!closing) Post(new { type = "voiceSetPrompt", requestId, ok = true });
                        return true;
                    }
                    case "voiceStop": {
                        voiceListening = false;
                        await Task.Run(() => {
                            if (audioEngine != null) audioEngine.SetVoiceTap("", null);
                            voiceMic.Stop();
                        });
                        if (!closing) Post(new { type = "voiceStop", requestId, ok = true });
                        return true;
                    }
                    case "voiceSetSlot": {
                        int slot = message.ContainsKey("slot") ? Convert.ToInt32(message["slot"]) : 0;
                        try { if (audioEngine != null) audioEngine.SetVoiceActiveSlot(slot); } catch { }
                        if (!closing) Post(new { type = "voiceSetSlot", requestId, ok = true, slot });
                        return true;
                    }
                    case "voiceSetVad": {
                        if (message.ContainsKey("vadThreshold"))
                            voiceMic.VadThreshold = (float)Convert.ToDouble(message["vadThreshold"]);
                        if (!closing) Post(new { type = "voiceSetVad", requestId, ok = true });
                        return true;
                    }
                    case "voiceSetLanguage": {
                        voiceLanguage = Json.Text(message, "language");
                        if (String.IsNullOrWhiteSpace(voiceLanguage)) voiceLanguage = "auto";
                        if (!closing) Post(new { type = "voiceSetLanguage", requestId, ok = true });
                        return true;
                    }
                    default:
                        return false;
                }
            } catch (Exception ex) {
                if (!closing) Post(new { type, requestId, ok = false, error = ex.Message });
                return true;
            }
        }
    }
}
