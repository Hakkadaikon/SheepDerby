using System;
using System.IO;
using Unity.Collections;
using UnityEditor.Media;
using UnityEngine;

namespace SheepDerby.Editor;

/// <summary>CaptureDriver が書き出した絵と音（Logs/pr-video）を、mp4 にまとめる。</summary>
public static class VideoMaker
{
    public static void Run()
    {
        const string folder = "Logs/pr-video";
        const int rate = 60, channels = 2, sampleRate = 48000;
        var files = Directory.GetFiles(folder, "f*.jpg");
        Array.Sort(files, StringComparer.Ordinal);
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.LoadImage(File.ReadAllBytes(files[0]));
        var video = new VideoTrackEncoderAttributes(new H264EncoderAttributes { gopSize = 60, numConsecutiveBFrames = 2, profile = UnityEditor.VideoEncodingProfile.H264High })
        {
            frameRate = new MediaRational(rate), width = (uint)texture.width, height = (uint)texture.height, targetBitRate = 16_000_000,
        };
        var audio = new AudioTrackAttributes { sampleRate = new MediaRational(sampleRate), channelCount = channels, language = "ja" };
        var bytes = File.ReadAllBytes(Path.Combine(folder, "sound.f32"));
        var sound = new float[bytes.Length / 4];
        Buffer.BlockCopy(bytes, 0, sound, 0, sound.Length * 4);
        var output = Path.Combine(folder, "SheepDerby-PR.mp4");
        const int block = sampleRate / rate * channels;
        using (var encoder = new MediaEncoder(output, video, audio))
        using (var samples = new NativeArray<float>(block, Allocator.Persistent))
            for (var i = 0; i < files.Length; i++)
            {
                texture.LoadImage(File.ReadAllBytes(files[i]));
                var frame = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
                frame.SetPixels32(texture.GetPixels32());
                encoder.AddFrame(frame);
                UnityEngine.Object.DestroyImmediate(frame);
                var span = samples.AsSpan();
                for (var k = 0; k < block; k++)
                {
                    // 最後は急に切れないよう、音を絞る
                    var fade = Mathf.Clamp01((files.Length - i) / 30f);
                    span[k] = i * block + k < sound.Length ? sound[i * block + k] * fade : 0;
                }
                encoder.AddSamples(samples);
            }
        Debug.Log($"[SD] video {files.Length} frames {texture.width}x{texture.height} audio={sound.Length / (float)(channels * sampleRate):F2}s {new FileInfo(output).Length / 1024}KB");
    }
}
