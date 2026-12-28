using System;
using Gk64Rgb;

public static class SoundCaptureTests
{
    static byte[] Bytes(params float[] samples)
    {
        byte[] b = new byte[samples.Length * 4];
        Buffer.BlockCopy(samples, 0, b, 0, b.Length);
        return b;
    }

    public static void StereoIsAveragedToMono()
    {
        float[] mono = new float[2];
        SoundMix.AddToMono(new float[] { 1, 0, 0.5f, -0.5f }, 2, 2, 0.5f, mono);
        Check.Equal(0.5f, mono[0]); Check.Equal(0f, mono[1]);
    }
    public static void ChannelsInSeparateBuffersAddUp()
    {
        // Two one-channel buffers, as some devices deliver them, give the same mono as one interleaved buffer.
        float[] apart = new float[2], together = new float[2];
        SoundMix.AddToMono(new float[] { 1, 0.5f }, 2, 1, 0.5f, apart);
        SoundMix.AddToMono(new float[] { 0, -0.5f }, 2, 1, 0.5f, apart);
        SoundMix.AddToMono(new float[] { 1, 0, 0.5f, -0.5f }, 2, 2, 0.5f, together);
        Check.Equal(together[0], apart[0]); Check.Equal(together[1], apart[1]);
    }
    public static void NoChannelsAddsNothing()
    {
        float[] mono = { 0.25f };
        SoundMix.AddToMono(new float[] { 1 }, 1, 0, 1, mono);
        Check.Equal(0.25f, mono[0]);
    }
    public static void FloatBytesBecomeMono()
    {
        float[] mono = { 9, 9, 9 }, samples = new float[6];
        int frames = SoundMix.BytesToMono(Bytes(0.5f, 0.25f, -1, 1), 16, 2, samples, mono);
        Check.Equal(2, frames);
        Check.Equal(0.375f, mono[0]); Check.Equal(0f, mono[1]);
    }
    public static void PartFramesAreLeftOut()
    {
        float[] mono = new float[4], samples = new float[8];
        Check.Equal(1, SoundMix.BytesToMono(Bytes(1, 1, 1), 12, 2, samples, mono), "one and a half stereo frames");
        Check.Equal(1f, mono[0]);
    }
    public static void BytesNeverOverrunTheMono()
    {
        float[] mono = new float[1], samples = new float[4];
        Check.Equal(1, SoundMix.BytesToMono(Bytes(1, 1, 1, 1), 16, 2, samples, mono));
    }
    public static void PactlDefaultSinkIsRead()
    {
        string info = "Server Name: PulseAudio (on PipeWire 1.0.5)\nDefault Sink: alsa_output.pci-0000_00_1f.3.analog-stereo\nDefault Source: alsa_input.pci-0000_00_1f.3.analog-stereo\n";
        Check.Equal("alsa_output.pci-0000_00_1f.3.analog-stereo", PulseText.DefaultSink(info));
        Check.Equal(null, PulseText.DefaultSink("Server Name: x\n"));
        Check.Equal(null, PulseText.DefaultSink(null));
    }
    public static void PactlDescriptionIsTheDefaultSinks()
    {
        string sinks = "Sink #47\n\tState: SUSPENDED\n\tName: hdmi\n\tDescription: HDMI Output\n\tDriver: PipeWire\n\n"
            + "Sink #48\n\tState: RUNNING\n\tName: speakers\n\tDescription: Built-in Audio Analog Stereo\n\tDriver: PipeWire\n";
        Check.Equal("Built-in Audio Analog Stereo", PulseText.Description(sinks, "speakers"));
        Check.Equal("HDMI Output", PulseText.Description(sinks, "hdmi"));
        Check.Equal(null, PulseText.Description(sinks, "headphones"));
        Check.Equal(null, PulseText.Description(null, "speakers"));
    }
    public static void CoreAudioCodesArePacked()
    {
        Check.Equal(0x644F7574u, SoundCapture.Selector("dOut"));
        Check.Equal(0x75696420u, SoundCapture.Selector("uid "));
    }
}
