using System;
using System.Collections;
using System.Linq;
using Unity.Collections;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.SceneManagement;

// 전투 화면과 실제 오디오 출력을 같은 프레임 시간으로 녹화한다.
internal sealed class BattleVideoRecorder : IDisposable
{
    const int Width = 1920, Height = 1080, Fps = 30;
    readonly Camera camera;
    readonly Canvas[] canvases;
    readonly RenderTexture previousTarget, target;
    readonly Texture2D frame;
    readonly MediaEncoder encoder;
    readonly int previousCaptureRate, channels;
    bool audioStarted;
    bool disposed;
    public int Frames { get; private set; }

    public BattleVideoRecorder(Scene scene, string path)
    {
        camera = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<Camera>()).FirstOrDefault(cam => cam != null);
        if (camera == null) throw new InvalidOperationException("전투 카메라가 없습니다.");

        previousCaptureRate = Time.captureFramerate;
        previousTarget = camera.targetTexture;
        target = new RenderTexture(Width, Height, 24);
        frame = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
        canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(c => (c.gameObject.scene == scene || c.GetComponent<BattleOverlay>() != null) && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
            .OrderBy(c => c.sortingOrder).ToArray();
        int plane = canvases.Length;
        foreach (var canvas in canvases)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = Mathf.Max(.3f, plane-- * .3f);
        }
        camera.targetTexture = target;
        Time.captureFramerate = Fps;

        channels = AudioSettings.GetConfiguration().speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
        var video = new VideoTrackAttributes { width = Width, height = Height, frameRate = new MediaRational(Fps), bitRateMode = UnityEditor.VideoBitrateMode.High };
        var audio = new AudioTrackAttributes { channelCount = (ushort)channels, sampleRate = new MediaRational(AudioSettings.outputSampleRate), language = "und" };
        try
        {
            encoder = new MediaEncoder(System.IO.Path.GetFullPath(path), video, audio);
            audioStarted = AudioRenderer.Start();
            if (!audioStarted) throw new InvalidOperationException("전투 오디오 녹화를 시작할 수 없습니다.");
        }
        catch { Dispose(); throw; }
    }

    public IEnumerator Capture()
    {
        while (!disposed)
        {
            yield return null;
            if (disposed) yield break;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            frame.Apply(false, false);
            RenderTexture.active = previous;
            if (!encoder.AddFrame(frame)) throw new InvalidOperationException("전투 영상 프레임 인코딩 실패");

            int samples = AudioRenderer.GetSampleCountForCaptureFrame();
            if (samples > 0)
            {
                using (var buffer = new NativeArray<float>(samples * channels, Allocator.Temp))
                {
                    if (!AudioRenderer.Render(buffer) || !encoder.AddSamples(buffer))
                        throw new InvalidOperationException("전투 오디오 인코딩 실패");
                }
            }
            Frames++;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (audioStarted) AudioRenderer.Stop();
        encoder?.Dispose();
        Time.captureFramerate = previousCaptureRate;
        camera.targetTexture = previousTarget;
        foreach (var canvas in canvases) if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        UnityEngine.Object.DestroyImmediate(frame);
        UnityEngine.Object.DestroyImmediate(target);
    }
}
