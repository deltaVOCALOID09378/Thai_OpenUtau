// ============================================================================
// 1. วัน/เดือน/ปี พ.ศ. กับ ปี ค.ศ.: 20 ธันวาคม 2569 / 20 December 2026
// 2. ชื่อไฟล์: NAudioOutput.cs
// 3. ลำดับเวอร์ชัน: 1.1
// 4. รายชื่อเครดิต: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau ]
// 5. ตำแหน่งที่จัดวาง: OpenUtau/NAudioOutput.cs
// 6. รายละเอียดการแก้ไขงาน: แก้ไขการคำนวณตำแหน่งเสียง WasapiOut สำหรับอุปกรณ์ 48kHz/หลายแชนแนล เพิ่ม ToStereo/Resample อัตโนมัติ และ Fallback ไป WaveOutEvent เพื่อไม่ให้เสียงเงียบ
// ============================================================================

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
#if WINDOWS
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
#endif
using OpenUtau.Audio;
using OpenUtau.Core;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.App {
#if !WINDOWS
    public class NAudioOutput : DummyAudioOutput { }
#else
    public class NAudioOutput : IAudioOutput {
        const int Channels = 2;
        const int SampleRate = 44100;
        const int PlaybackLatencyMs = 50;

        private readonly object lockObj = new object();
        private WaveOutEvent? waveOutEvent;
        private WasapiOut? wasapiOut;
        private int deviceNumber;

        // Auto-mode fields
        private MMDeviceEnumerator? mmEnumerator;
        private DefaultDeviceNotificationClient? notificationClient;

        private bool usingWasapiFallbackToWaveOut;

        public NAudioOutput() {
            if (Preferences.Default.UseSystemDefaultAudioDevice) {
                TryInitEndpointNotification();
                return;
            }
            if (Guid.TryParse(Preferences.Default.PlaybackDevice, out var guid)) {
                SelectDevice(guid, Preferences.Default.PlaybackDeviceNumber);
            } else {
                SelectDevice(new Guid(), 0);
            }
        }

        private void TryInitEndpointNotification() {
            try {
                mmEnumerator ??= new MMDeviceEnumerator();
                if (notificationClient == null) {
                    notificationClient = new DefaultDeviceNotificationClient(() => Task.Run(() => PlaybackManager.Inst.StopPlayback()));
                    mmEnumerator.RegisterEndpointNotificationCallback(notificationClient);
                }
            } catch (Exception ex) {
                Log.Warning(ex, "Failed to register WASAPI default device notification client.");
            }
        }

        private static ISampleProvider PrepareStereoSampleProvider(ISampleProvider sampleProvider) {
            if (sampleProvider.WaveFormat.SampleRate != SampleRate) {
                sampleProvider = new WdlResamplingSampleProvider(sampleProvider, SampleRate);
            }
            if (sampleProvider.WaveFormat.Channels == 1) {
                sampleProvider = sampleProvider.ToStereo();
            }
            return sampleProvider;
        }

        // Fired when WasapiOut stops unexpectedly (e.g. USB headset unplugged).
        private void OnWasapiPlaybackStopped(object? sender, StoppedEventArgs e) {
            if (e.Exception != null) {
                Log.Warning(e.Exception, "WasapiOut stopped unexpectedly.");
                Task.Run(() => PlaybackManager.Inst.StopPlayback());
            }
        }

        public PlaybackState PlaybackState {
            get {
                lock (lockObj) {
                    if (Preferences.Default.UseSystemDefaultAudioDevice && !usingWasapiFallbackToWaveOut) {
                        return wasapiOut == null ? PlaybackState.Stopped : wasapiOut.PlaybackState;
                    }
                    return waveOutEvent == null ? PlaybackState.Stopped : waveOutEvent.PlaybackState;
                }
            }
        }

        public int DeviceNumber => deviceNumber;

        public long GetPosition() {
            lock (lockObj) {
                if (Preferences.Default.UseSystemDefaultAudioDevice && !usingWasapiFallbackToWaveOut) {
                    if (wasapiOut == null) {
                        return 0;
                    }
                    int avgBytesPerSec = wasapiOut.OutputWaveFormat.AverageBytesPerSecond;
                    if (avgBytesPerSec > 0) {
                        double seconds = (double)wasapiOut.GetPosition() / avgBytesPerSec;
                        return (long)(seconds * SampleRate * sizeof(float));
                    }
                    return wasapiOut.GetPosition() / Channels;
                }
                return waveOutEvent == null ? 0 : waveOutEvent.GetPosition() / Channels;
            }
        }

        public void Init(ISampleProvider sampleProvider) {
            lock (lockObj) {
                var prepared = PrepareStereoSampleProvider(sampleProvider);
                usingWasapiFallbackToWaveOut = false;
                if (Preferences.Default.UseSystemDefaultAudioDevice) {
                    TryInitEndpointNotification();
                    if (wasapiOut != null) {
                        wasapiOut.PlaybackStopped -= OnWasapiPlaybackStopped;
                        wasapiOut.Stop();
                        wasapiOut.Dispose();
                        wasapiOut = null;
                    }
                    if (waveOutEvent != null) {
                        waveOutEvent.Stop();
                        waveOutEvent.Dispose();
                        waveOutEvent = null;
                    }
                    try {
                        wasapiOut = new WasapiOut(AudioClientShareMode.Shared, PlaybackLatencyMs);
                        wasapiOut.PlaybackStopped += OnWasapiPlaybackStopped;
                        wasapiOut.Init(prepared);
                    } catch (Exception ex) {
                        Log.Warning(ex, "WasapiOut init failed; falling back to WaveOutEvent default device.");
                        if (wasapiOut != null) {
                            wasapiOut.PlaybackStopped -= OnWasapiPlaybackStopped;
                            wasapiOut.Dispose();
                            wasapiOut = null;
                        }
                        usingWasapiFallbackToWaveOut = true;
                        waveOutEvent = new WaveOutEvent() {
                            DeviceNumber = -1,
                            DesiredLatency = PlaybackLatencyMs,
                            NumberOfBuffers = 2,
                        };
                        waveOutEvent.Init(prepared);
                    }
                } else {
                    if (wasapiOut != null) {
                        wasapiOut.PlaybackStopped -= OnWasapiPlaybackStopped;
                        wasapiOut.Stop();
                        wasapiOut.Dispose();
                        wasapiOut = null;
                    }
                    if (waveOutEvent != null) {
                        waveOutEvent.Stop();
                        waveOutEvent.Dispose();
                        waveOutEvent = null;
                    }
                    int safeDevice = (deviceNumber >= 0 && deviceNumber < WaveOut.DeviceCount) ? deviceNumber : -1;
                    waveOutEvent = new WaveOutEvent() {
                        DeviceNumber = safeDevice,
                        DesiredLatency = PlaybackLatencyMs,
                        NumberOfBuffers = 2,
                    };
                    waveOutEvent.Init(prepared);
                }
            }
        }

        public void Pause() {
            lock (lockObj) {
                if (Preferences.Default.UseSystemDefaultAudioDevice && !usingWasapiFallbackToWaveOut) {
                    wasapiOut?.Pause();
                } else {
                    waveOutEvent?.Pause();
                }
            }
        }

        public void Play() {
            lock (lockObj) {
                if (Preferences.Default.UseSystemDefaultAudioDevice && !usingWasapiFallbackToWaveOut) {
                    wasapiOut?.Play();
                } else {
                    waveOutEvent?.Play();
                }
            }
        }

        public void Stop() {
            lock (lockObj) {
                if (notificationClient != null && mmEnumerator != null) {
                    try {
                        mmEnumerator.UnregisterEndpointNotificationCallback(notificationClient);
                    } catch { }
                    notificationClient = null;
                }
                if (wasapiOut != null) {
                    wasapiOut.PlaybackStopped -= OnWasapiPlaybackStopped;
                    wasapiOut.Stop();
                    wasapiOut.Dispose();
                    wasapiOut = null;
                }
                if (waveOutEvent != null) {
                    waveOutEvent.Stop();
                    waveOutEvent.Dispose();
                    waveOutEvent = null;
                }
                usingWasapiFallbackToWaveOut = false;
            }
        }

        public void SelectDevice(Guid guid, int deviceNumber) {
            if (Preferences.Default.UseSystemDefaultAudioDevice) {
                return;
            }
            Preferences.Default.PlaybackDevice = guid.ToString();
            Preferences.Default.PlaybackDeviceNumber = deviceNumber;
            Preferences.Save();
            // Product guid may not be unique. Use device number first.
            if (deviceNumber >= 0 && deviceNumber < WaveOut.DeviceCount && WaveOut.GetCapabilities(deviceNumber).ProductGuid == guid) {
                this.deviceNumber = deviceNumber;
                return;
            }
            // If guid does not match, device number may have changed. Search guid instead.
            this.deviceNumber = 0;
            for (int i = 0; i < WaveOut.DeviceCount; ++i) {
                if (WaveOut.GetCapabilities(i).ProductGuid == guid) {
                    this.deviceNumber = i;
                    break;
                }
            }
        }

        public List<AudioOutputDevice> GetOutputDevices() {
            if (Preferences.Default.UseSystemDefaultAudioDevice) {
                return new List<AudioOutputDevice>();
            }
            var outDevices = new List<AudioOutputDevice>();
            for (int i = 0; i < WaveOut.DeviceCount; ++i) {
                var capability = WaveOut.GetCapabilities(i);
                outDevices.Add(new AudioOutputDevice {
                    api = "WaveOut",
                    name = capability.ProductName,
                    deviceNumber = i,
                    guid = capability.ProductGuid,
                });
            }
            return outDevices;
        }

        // Implements IMMNotificationClient; only acts on default render device changes.
        private class DefaultDeviceNotificationClient : IMMNotificationClient {
            private readonly Action onDefaultRenderDeviceChanged;

            public DefaultDeviceNotificationClient(Action onDefaultRenderDeviceChanged) {
                this.onDefaultRenderDeviceChanged = onDefaultRenderDeviceChanged;
            }

            public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId) {
                if (flow == DataFlow.Render && role == Role.Multimedia) {
                    onDefaultRenderDeviceChanged();
                }
            }

            public void OnDeviceAdded(string pwstrDeviceId) { }
            public void OnDeviceRemoved(string deviceId) { }
            public void OnDeviceStateChanged(string deviceId, DeviceState newState) { }
            public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
        }
    }
#endif
}
