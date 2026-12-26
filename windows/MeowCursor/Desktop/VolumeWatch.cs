using System.Runtime.InteropServices;
using MeowCursor.Guard;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;
using Windows.Win32.Media.Audio.Endpoints;
using Windows.Win32.System.Com;

namespace MeowCursor.Desktop;

/// <summary>
/// Notices when the volume changes, by a key or in any other way. Listening to the sound device instead of the keyboard
/// needs no special rights. Port of DesktopVolume.swift.
/// </summary>
internal sealed class VolumeWatch : IDisposable
{
    private readonly Listener listener = new();
    private IMMDeviceEnumerator? devices;
    private IAudioEndpointVolume? endpoint;

    public VolumeWatch()
    {
        try
        {
            devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            devices.RegisterEndpointNotificationCallback(listener);
        }
        catch (COMException e)
        {
            Log.Write("the volume cannot be watched", e);
            devices = null;
        }
        Attach();
    }

    /// <summary>True once after every change.</summary>
    public bool TakeChange() => listener.TakeChange();

    /// <summary>Called now and then: follows the sound to another device, for example to headphones.</summary>
    public void Check()
    {
        if (listener.TakeNewDevice()) Attach();
    }

    public void Dispose()
    {
        Detach();
        try
        {
            devices?.UnregisterEndpointNotificationCallback(listener);
        }
        catch (COMException e)
        {
            Log.Write("could not stop watching sound devices", e);
        }
        devices = null;
    }

    private unsafe void Attach()
    {
        Detach();
        if (devices is null) return;
        try
        {
            devices.GetDefaultAudioEndpoint(EDataFlow.eRender, ERole.eMultimedia, out var device);
            var kind = typeof(IAudioEndpointVolume).GUID;
            device.Activate(&kind, CLSCTX.CLSCTX_ALL, null, out var volume);
            endpoint = (IAudioEndpointVolume)volume;
            BOOL muted;
            endpoint.GetMasterVolumeLevelScalar(out var level);
            endpoint.GetMute(&muted);
            // Another device is not a change of the volume, so remember where this one stands.
            listener.Start(level, muted);
            endpoint.RegisterControlChangeNotify(listener);
        }
        catch (COMException e)
        {
            // A computer without a sound device: the cat just never meows.
            Log.Write("no sound device to watch", e);
            endpoint = null;
        }
    }

    private void Detach()
    {
        if (endpoint is null) return;
        try
        {
            endpoint.UnregisterControlChangeNotify(listener);
        }
        catch (COMException e)
        {
            Log.Write("could not let go of the last sound device", e);
        }
        endpoint = null;
    }

    /// <summary>Windows calls this on its own threads, so it only sets flags.</summary>
    private sealed class Listener : IAudioEndpointVolumeCallback, IMMNotificationClient
    {
        private readonly Lock gate = new();
        private float level;
        private bool muted, changed, newDevice;

        public void Start(float startLevel, bool startMuted)
        {
            lock (gate) (level, muted, changed) = (startLevel, startMuted, false);
        }

        public bool TakeChange()
        {
            lock (gate) return Take(ref changed);
        }

        public bool TakeNewDevice()
        {
            lock (gate) return Take(ref newDevice);
        }

        public unsafe void OnNotify(AUDIO_VOLUME_NOTIFICATION_DATA* data)
        {
            var (newLevel, newMuted) = (data->fMasterVolume, (bool)data->bMuted);
            lock (gate)
            {
                // Windows also reports when nothing is different.
                changed |= newMuted != muted || MathF.Abs(newLevel - level) > 0.0001f;
                (level, muted) = (newLevel, newMuted);
            }
        }

        public void OnDefaultDeviceChanged(EDataFlow flow, ERole role, PCWSTR device)
        {
            if (flow != EDataFlow.eRender || role != ERole.eMultimedia) return;
            lock (gate) newDevice = true;
        }

        public void OnDeviceStateChanged(PCWSTR device, DEVICE_STATE state) { }
        public void OnDeviceAdded(PCWSTR device) { }
        public void OnDeviceRemoved(PCWSTR device) { }
        public void OnPropertyValueChanged(PCWSTR device, PROPERTYKEY key) { }

        private static bool Take(ref bool flag)
        {
            var was = flag;
            flag = false;
            return was;
        }
    }
}
