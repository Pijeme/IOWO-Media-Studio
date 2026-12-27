using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Iowo {
    internal sealed class VoiceMicDeviceInfo {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool IsDefault { get; set; }
    }

    internal sealed class VoiceSpeechChunkEventArgs : EventArgs {
        public byte[] WavBytes { get; set; }
        public double DurationSeconds { get; set; }
        public float PeakRms { get; set; }
    }

    internal sealed class VoiceMicLevelEventArgs : EventArgs {
        public float Rms { get; set; }
        public bool Speaking { get; set; }
    }

    internal sealed class VoiceDeviceLostEventArgs : EventArgs {
        public string DeviceId { get; set; }
        public string DeviceName { get; set; }
        public string Reason { get; set; }
    }

    internal sealed class VoiceMicCapture : IDisposable {
        private const int TargetRate = 16000;
        private const int PreRollSamples = (int)(TargetRate * 0.45);
        private const int OverlapSamples = (int)(TargetRate * 0.90);
        private const int MinSpeechSamples = (int)(TargetRate * 0.70);
        private const int PreferredMinSamples = (int)(TargetRate * 2.4);
        private const int MaxChunkSamples = (int)(TargetRate * 5.5);
        private const int SilenceEndSamples = (int)(TargetRate * 0.75);
        private const int ShortSilenceEndSamples = (int)(TargetRate * 1.15);

        private readonly object sync = new object();
        private WasapiCapture capture;
        private WaveFormat sourceFormat;
        private Timer healthTimer;
        private string activeDeviceId;
        private string activeDeviceName;
        private bool isRunning;
        private bool previewOnly;
        private bool externalMode;
        private bool lostRaised;

        private readonly float[] preRoll = new float[PreRollSamples];
        private int preRollPos;
        private int preRollCount;

        private readonly List<float> speechBuf = new List<float>(MaxChunkSamples + PreRollSamples);
        private bool inSpeech;
        private int silenceCount;
        private float speechPeakRms;
        private DateTime lastLevelEmit = DateTime.MinValue;

        public float VadThreshold { get; set; }
        public int MaxChunkMs { get; set; }
        public string ActiveDeviceId { get { lock (sync) { return activeDeviceId ?? ""; } } }
        public string ActiveDeviceName { get { lock (sync) { return activeDeviceName ?? ""; } } }
        public bool IsRunning { get { lock (sync) { return isRunning; } } }

        public event EventHandler<VoiceSpeechChunkEventArgs> SpeechChunkReady;
        public event EventHandler<VoiceMicLevelEventArgs> LevelChanged;
        public event EventHandler<VoiceDeviceLostEventArgs> DeviceLost;

        public VoiceMicCapture() {
            VadThreshold = 0.012f;
            MaxChunkMs = 5500;
        }

        public static VoiceMicDeviceInfo[] ListDevices() {
            var list = new List<VoiceMicDeviceInfo>();
            try {
                using (var enumerator = new MMDeviceEnumerator()) {
                    string defaultId = null;
                    try {
                        using (var def = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications)) defaultId = def.ID;
                    } catch { }
                    if (defaultId == null) {
                        try {
                            using (var def = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console)) defaultId = def.ID;
                        } catch { }
                    }
                    foreach (var dev in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active)) {
                        try {
                            list.Add(new VoiceMicDeviceInfo {
                                Id = dev.ID,
                                Name = dev.FriendlyName,
                                IsDefault = String.Equals(dev.ID, defaultId, StringComparison.OrdinalIgnoreCase)
                            });
                        } finally {
                            dev.Dispose();
                        }
                    }
                }
            } catch { }
            return list.OrderByDescending(d => d.IsDefault).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        public void Start(string deviceId, bool meterPreviewOnly = false) {
            lock (sync) {
                StopLocked();
                MMDevice chosen = null;
                using (var enumerator = new MMDeviceEnumerator()) {
                    if (!String.IsNullOrWhiteSpace(deviceId)) {
                        try {
                            var dev = enumerator.GetDevice(deviceId);
                            if (dev != null && dev.State == DeviceState.Active) chosen = dev;
                            else if (dev != null) dev.Dispose();
                        } catch { }
                    }
                    if (chosen == null && String.IsNullOrWhiteSpace(deviceId)) {
                        try { chosen = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console); } catch { }
                    }
                }
                if (chosen == null)
                    throw new InvalidOperationException("The selected audio input is not available. Choose another active microphone.");

                activeDeviceId = chosen.ID;
                activeDeviceName = chosen.FriendlyName;
                previewOnly = meterPreviewOnly;
                externalMode = false;
                lostRaised = false;

                capture = new WasapiCapture(chosen);
                sourceFormat = capture.WaveFormat;
                ResetBuffersLocked();

                capture.DataAvailable += OnDataAvailable;
                capture.RecordingStopped += OnRecordingStopped;
                capture.StartRecording();
                isRunning = true;

                if (!previewOnly) {
                    healthTimer = new Timer(CheckDeviceHealth, null, 2000, 2000);
                }
            }
        }

        private void CheckDeviceHealth(object state) {
            string devId, devName;
            lock (sync) {
                if (!isRunning || previewOnly || lostRaised) return;
                devId = activeDeviceId;
                devName = activeDeviceName;
            }
            bool stillActive = false;
            try {
                using (var enumerator = new MMDeviceEnumerator()) {
                    var dev = enumerator.GetDevice(devId);
                    if (dev != null) {
                        stillActive = dev.State == DeviceState.Active;
                        dev.Dispose();
                    }
                }
            } catch { stillActive = false; }

            if (!stillActive) {
                RaiseDeviceLost(devId, devName, "The audio input device was disconnected or became unavailable.");
            }
        }

        private void RaiseDeviceLost(string devId, string devName, string reason) {
            bool shouldNotify = false;
            lock (sync) {
                if (isRunning && !lostRaised && !previewOnly) {
                    lostRaised = true;
                    shouldNotify = true;
                    StopLocked();
                }
            }
            if (shouldNotify) {
                var handler = DeviceLost;
                if (handler != null) handler(this, new VoiceDeviceLostEventArgs { DeviceId = devId, DeviceName = devName, Reason = reason });
            }
        }

        private void ResetBuffersLocked() {
            Array.Clear(preRoll, 0, preRoll.Length);
            preRollPos = 0;
            preRollCount = 0;
            speechBuf.Clear();
            inSpeech = false;
            silenceCount = 0;
            speechPeakRms = 0f;
        }

        private void OnRecordingStopped(object sender, StoppedEventArgs e) {
            if (e != null && e.Exception != null) {
                string id, name;
                lock (sync) { id = activeDeviceId; name = activeDeviceName; }
                RaiseDeviceLost(id, name, e.Exception.Message);
            }
        }

        public void StartExternal(string sourceId, string sourceName, bool meterPreviewOnly = false) {
            lock (sync) {
                StopLocked();
                activeDeviceId = sourceId ?? "studio:media";
                activeDeviceName = sourceName ?? "Studio Audio";
                previewOnly = meterPreviewOnly;
                externalMode = true;
                lostRaised = false;
                ResetBuffersLocked();
                isRunning = true;
            }
        }

        public void FeedExternalMono(float[] monoSource, int sampleRate) {
            if (monoSource == null || monoSource.Length == 0 || sampleRate <= 0) return;
            ProcessMonoBlock(monoSource, sampleRate);
        }

        private void OnDataAvailable(object sender, WaveInEventArgs e) {
            if (e.BytesRecorded <= 0) return;
            WaveFormat fmt;
            lock (sync) {
                if (!isRunning || externalMode || sourceFormat == null) return;
                fmt = sourceFormat;
            }
            float[] monoSource = DecodeToMonoFloat(e.Buffer, e.BytesRecorded, fmt);
            if (monoSource.Length == 0) return;
            ProcessMonoBlock(monoSource, fmt.SampleRate);
        }

        private void ProcessMonoBlock(float[] monoSource, int srcRate) {
            VoiceSpeechChunkEventArgs readyChunk = null;
            float rms = 0f;
            bool speakingNow = false;
            bool emitLevel = false;

            lock (sync) {
                if (!isRunning) return;
                float[] samples16k = ResampleTo16k(monoSource, srcRate);
                if (samples16k.Length == 0) return;

                double sumSq = 0;
                for (int i = 0; i < samples16k.Length; i++) {
                    float v = samples16k[i];
                    sumSq += v * v;
                }
                rms = (float)Math.Sqrt(sumSq / samples16k.Length);

                if (!previewOnly) {
                    float startThreshold = Math.Max(0.003f, VadThreshold);
                    float keepThreshold = startThreshold * 0.55f;
                    bool frameActive = inSpeech ? (rms >= keepThreshold) : (rms >= startThreshold);

                    if (!inSpeech) {
                        if (frameActive) {
                            inSpeech = true;
                            silenceCount = 0;
                            speechPeakRms = rms;
                            speechBuf.Clear();
                            CopyPreRollIntoSpeechLocked();
                            speechBuf.AddRange(samples16k);
                        } else {
                            AppendPreRollLocked(samples16k);
                        }
                    } else {
                        speechBuf.AddRange(samples16k);
                        if (rms > speechPeakRms) speechPeakRms = rms;
                        if (frameActive) silenceCount = 0;
                        else silenceCount += samples16k.Length;

                        int neededSilence = speechBuf.Count < PreferredMinSamples ? ShortSilenceEndSamples : SilenceEndSamples;
                        int maxSamples = (int)(TargetRate * (Math.Max(1500, Math.Min(6000, MaxChunkMs)) / 1000.0));
                        bool endedBySilence = silenceCount >= neededSilence;
                        bool reachedMax = speechBuf.Count >= maxSamples;

                        if (endedBySilence || reachedMax) {
                            if (speechBuf.Count >= MinSpeechSamples) {
                                readyChunk = new VoiceSpeechChunkEventArgs {
                                    WavBytes = EncodeWav16kMono(speechBuf),
                                    DurationSeconds = (double)speechBuf.Count / TargetRate,
                                    PeakRms = speechPeakRms
                                };
                            }
                            if (reachedMax && !endedBySilence) {
                                int keep = Math.Min(OverlapSamples, speechBuf.Count);
                                var tail = speechBuf.GetRange(speechBuf.Count - keep, keep);
                                speechBuf.Clear();
                                speechBuf.AddRange(tail);
                                speechPeakRms = rms;
                            } else {
                                speechBuf.Clear();
                                inSpeech = false;
                                silenceCount = 0;
                                speechPeakRms = 0f;
                                AppendPreRollLocked(samples16k);
                            }
                        }
                    }
                    speakingNow = inSpeech;
                }

                var now = DateTime.UtcNow;
                if ((now - lastLevelEmit).TotalMilliseconds >= 65) {
                    lastLevelEmit = now;
                    emitLevel = true;
                }
            }

            if (emitLevel) {
                var lvl = LevelChanged;
                if (lvl != null) lvl(this, new VoiceMicLevelEventArgs { Rms = rms, Speaking = speakingNow });
            }
            if (readyChunk != null) {
                var handler = SpeechChunkReady;
                if (handler != null) handler(this, readyChunk);
            }
        }

        private void AppendPreRollLocked(float[] samples) {
            for (int i = 0; i < samples.Length; i++) {
                preRoll[preRollPos] = samples[i];
                preRollPos = (preRollPos + 1) % PreRollSamples;
                if (preRollCount < PreRollSamples) preRollCount++;
            }
        }

        private void CopyPreRollIntoSpeechLocked() {
            if (preRollCount == 0) return;
            int start = (preRollPos - preRollCount + PreRollSamples) % PreRollSamples;
            for (int i = 0; i < preRollCount; i++) speechBuf.Add(preRoll[(start + i) % PreRollSamples]);
            preRollCount = 0;
            preRollPos = 0;
        }

        private static float[] DecodeToMonoFloat(byte[] buffer, int bytesRecorded, WaveFormat fmt) {
            int channels = Math.Max(1, fmt.Channels);
            if (fmt.Encoding == WaveFormatEncoding.IeeeFloat || (fmt.Encoding == WaveFormatEncoding.Extensible && fmt.BitsPerSample == 32)) {
                int frames = (bytesRecorded / 4) / channels;
                var mono = new float[frames];
                for (int f = 0; f < frames; f++) {
                    float sum = 0f;
                    int baseByte = f * channels * 4;
                    for (int c = 0; c < channels; c++) sum += BitConverter.ToSingle(buffer, baseByte + c * 4);
                    mono[f] = sum / channels;
                }
                return mono;
            }
            if (fmt.BitsPerSample == 16) {
                int frames = (bytesRecorded / 2) / channels;
                var mono = new float[frames];
                for (int f = 0; f < frames; f++) {
                    float sum = 0f;
                    int baseByte = f * channels * 2;
                    for (int c = 0; c < channels; c++) sum += BitConverter.ToInt16(buffer, baseByte + c * 2) / 32768f;
                    mono[f] = sum / channels;
                }
                return mono;
            }
            return new float[0];
        }

        private static float[] ResampleTo16k(float[] input, int srcRate) {
            if (srcRate == TargetRate) return input;
            double ratio = (double)srcRate / TargetRate;
            int outLen = Math.Max(1, (int)(input.Length / ratio));
            var output = new float[outLen];
            for (int i = 0; i < outLen; i++) {
                double srcPos = i * ratio;
                int idx = (int)srcPos;
                double frac = srcPos - idx;
                float s0 = input[Math.Min(idx, input.Length - 1)];
                float s1 = input[Math.Min(idx + 1, input.Length - 1)];
                output[i] = (float)(s0 + (s1 - s0) * frac);
            }
            return output;
        }

        public static byte[] EncodeWav16kMono(IList<float> samples) {
            int dataBytes = samples.Count * 2;
            using (var ms = new MemoryStream(44 + dataBytes))
            using (var bw = new BinaryWriter(ms)) {
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });
                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(TargetRate);
                bw.Write(TargetRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < samples.Count; i++) {
                    float v = samples[i];
                    if (v > 1f) v = 1f;
                    else if (v < -1f) v = -1f;
                    bw.Write((short)(v * 32767f));
                }
                return ms.ToArray();
            }
        }

        private void StopLocked() {
            isRunning = false;
            if (healthTimer != null) {
                try { healthTimer.Dispose(); } catch { }
                healthTimer = null;
            }
            if (capture != null) {
                try { capture.DataAvailable -= OnDataAvailable; } catch { }
                try { capture.RecordingStopped -= OnRecordingStopped; } catch { }
                try { capture.StopRecording(); } catch { }
                try { capture.Dispose(); } catch { }
                capture = null;
            }
            ResetBuffersLocked();
        }

        public void Stop() { lock (sync) { StopLocked(); } }
        public void Dispose() { Stop(); }
    }
}
