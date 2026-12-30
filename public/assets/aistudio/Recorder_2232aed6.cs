#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Diagnostics;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace Wildbrush.App
{
    /// <summary>
    /// Records picture and game sound offline, one frame at a time: frames go raw into ffmpeg, the
    /// sound out of Unity's AudioRenderer into a file, and the two are joined at the end. Shared with
    /// our town game.
    /// </summary>
    internal sealed class Recorder
    {
        private readonly int Width, Height, Fps;
        private readonly RenderTexture target;
        private readonly Texture2D image;
        private readonly string path, picture, raw;
        private Process video;
        private BinaryWriter audio;
        private int channels;
        private byte[] frame;

        public int Frames { get; private set; }

        public Recorder(string path, Camera camera, int width = 1920, int height = 1080, int fps = 60)
        {
            Width = width;
            Height = height;
            Fps = fps;
            this.path = Path.GetFullPath(path);
            picture = this.path + ".video.mp4";
            raw = this.path + ".f32";
            Directory.CreateDirectory(Path.GetDirectoryName(this.path));
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            Time.captureFramerate = Fps;
        }

        /// <summary>Begin to write; frames before this only let things settle.</summary>
        public void Begin()
        {
            video = Ffmpeg($"-f rawvideo -pix_fmt rgb24 -s {Width}x{Height} -r {Fps} -i - -vf vflip " +
                           $"-c:v libx264 -preset medium -crf 20 -maxrate 8M -bufsize 16M -pix_fmt yuv420p \"{picture}\"", true);
            channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            audio = new BinaryWriter(File.Create(raw));
            if (!AudioRenderer.Start()) UnityEngine.Debug.LogError("film: no sound recording");
        }

        /// <summary>At the end of a frame. <paramref name="veil"/> from 0 to 1 darkens the picture.</summary>
        public void Take(float veil)
        {
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            NativeArray<byte> pixels = image.GetRawTextureData<byte>();
            if (frame == null) frame = new byte[pixels.Length];
            pixels.CopyTo(frame);
            if (veil > 0f) Darken(veil);
            video.StandardInput.BaseStream.Write(frame, 0, frame.Length);

            int samples = AudioRenderer.GetSampleCountForCaptureFrame();
            using (var buffer = new NativeArray<float>(samples * channels, Allocator.Temp))
            {
                AudioRenderer.Render(buffer);
                foreach (float v in buffer) audio.Write(v);
            }
            Frames++;
        }

        private void Darken(float veil)
        {
            int keep = Mathf.RoundToInt(256 * (1f - Mathf.Clamp01(veil)));
            int r = 0x0a * (256 - keep), g = 0x0a * (256 - keep), b = 0x16 * (256 - keep);
            for (int i = 0; i < frame.Length; i += 3)
            {
                frame[i] = (byte)((frame[i] * keep + r) >> 8);
                frame[i + 1] = (byte)((frame[i + 1] * keep + g) >> 8);
                frame[i + 2] = (byte)((frame[i + 2] * keep + b) >> 8);
            }
        }

        public void Finish()
        {
            AudioRenderer.Stop();
            audio.Close();
            video.StandardInput.Close();
            video.WaitForExit();
            string sound = $"-f f32le -ar {AudioSettings.outputSampleRate} -ac {channels} -i \"{raw}\"";
            Process join = Ffmpeg($"-i \"{picture}\" {sound} -map 0:v -map 1:a -c:v copy -c:a aac -b:a 192k " +
                                  $"-movflags +faststart -shortest \"{path}\"", false);
            join.WaitForExit();
            if (join.ExitCode != 0 || video.ExitCode != 0) throw new Exception("film: ffmpeg failed");
            File.Delete(picture);
            File.Delete(raw);
        }

        private static Process Ffmpeg(string arguments, bool fed) => Process.Start(new ProcessStartInfo
        {
            FileName = "/usr/bin/ffmpeg",
            Arguments = "-hide_banner -loglevel error -y " + arguments,
            UseShellExecute = false,
            RedirectStandardInput = fed
        });
    }
}
#endif
