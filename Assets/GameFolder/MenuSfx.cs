using System;
using UnityEngine;

// 메인 화면 효과음. 소리 파일 없이 코드로 만든다(처음 쓸 때 한 번 계산). 음량은 설정의 효과음(SFX) 음량을 따른다.
//  - Click: 버튼을 눌렀을 때 '딸깍' + 짧은 전자음(UiSounds가 모든 버튼에 붙인다)
//  - Tick: 슬라이더를 움직일 때 가벼운 '틱'
//  - DoorCreak: 문에 마우스를 올려 문이 살짝 열릴 때 나는 낮은 끙 소리
//  - DoorOpen: 문을 밀고 들어갈 때 걸쇠 '철컥' + 무거운 문이 밀리는 소리
//  - Step: 콘크리트 바닥을 걷는 발소리(부를 때마다 조금씩 다르게)
// 들어 보려면 Tools > Main Menu > Export Menu Sounds → Logs/Sfx-*.wav
public static class MenuSfx
{
    private const int Rate = 44100;
    private static AudioSource source;
    private static AudioClip click, tick, creak, open;
    private static float lastTick = -1;
    private static AudioClip[] steps;
    private static int stepIndex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { source = null; stepIndex = 0; Played = 0; lastTick = -1; }

    /// <summary>지금까지 낸 효과음 수(검증용)</summary>
    public static int Played { get; private set; }

    public static void Click() => Play(click ??= Clip("MenuClick", MakeClick()), .7f);
    /// <summary>슬라이더를 움직일 때의 짧고 가벼운 '틱'. 너무 자주 울리지 않게 0.05초에 한 번만.</summary>
    public static void Tick()
    {
        if (Time.unscaledTime - lastTick < .05f) return;
        lastTick = Time.unscaledTime;
        Play(tick ??= Clip("MenuTick", MakeTick()), .35f);
    }
    public static void DoorCreak() => Play(creak ??= Clip("DoorCreak", MakeGroan(.5f, 7, .9f)), .22f);
    public static void DoorOpen() => Play(open ??= Clip("DoorOpen", MakeDoorOpen()), .42f);
    public static void Step()
    {
        if (steps == null) { steps = new AudioClip[4]; for (int i = 0; i < steps.Length; i++) steps[i] = Clip("Step" + i, MakeStep(i)); }
        Play(steps[stepIndex++ % steps.Length], .3f);
    }

    /// <summary>확인용: 효과음 파형을 그대로 돌려준다(click, tick, creak, open, step).</summary>
    public static float[] Render(string name) => name switch
    {
        "click" => MakeClick(), "tick" => MakeTick(), "creak" => MakeGroan(.5f, 7, .9f), "open" => MakeDoorOpen(), _ => MakeStep(0),
    };

    private static void Play(AudioClip clip, float volume)
    {
        if (source == null)
        {
            var go = new GameObject("MenuSfx");
            UnityEngine.Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0f; source.priority = 8;
        }
        GameSettings.Initialize();
        source.PlayOneShot(clip, volume * GameSettings.Current.sfx);
        Played++;
    }

    private static AudioClip Clip(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ---------- 소리 만들기 ----------

    private static float[] MakeClick()
    {
        var rnd = new System.Random(3);
        int n = (int)(Rate * .11f); var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            lp += (((float)rnd.NextDouble() * 2 - 1) - lp) * .35f;
            d[i] = lp * .9f * Mathf.Exp(-t / .0025f)                                   // 스위치 '딸깍'
                 + .45f * Mathf.Sin(2 * Mathf.PI * 1850f * t) * Mathf.Exp(-t / .02f)     // 짧은 전자음
                 + .3f * Mathf.Sin(2 * Mathf.PI * 150f * t) * Mathf.Exp(-t / .03f);      // 눌리는 무게감
        }
        return Normalize(d, .8f);
    }

    private static float[] MakeTick()
    {
        int n = (int)(Rate * .03f); var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            d[i] = Mathf.Sin(2 * Mathf.PI * 2400f * t) * Mathf.Exp(-t / .006f) + .4f * Mathf.Sin(2 * Mathf.PI * 300f * t) * Mathf.Exp(-t / .008f);
        }
        return Normalize(d, .6f);
    }

    // 무거운 철문이 경첩에서 낮게 끙 하고 밀리는 소리. 맑은 음(삐-)이 나지 않게, 거친 잡음을 넓은 저음 대역으로만 걸러
    // 마찰처럼 들쭉날쭉 세기를 바꾼다.
    private static float[] MakeGroan(float seconds, int seed, float level)
    {
        var rnd = new System.Random(seed);
        int n = (int)(Rate * seconds); var x = new float[n];
        float grain = 0, target = 0, next = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            if (i >= next) { target = .35f + .65f * (float)rnd.NextDouble(); next = i + Rate / (22 + rnd.Next(18)); } // 걸렸다 미끄러지는 마찰
            grain += (target - grain) * .004f;
            float env = Mathf.Sin(Mathf.PI * t); env *= env;
            x[i] = ((float)rnd.NextDouble() * 2 - 1) * env * grain;
        }
        var low = Resonate(x, 170f, .975f);
        var mid = Resonate(x, 430f, .97f);
        var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = low[i] + .55f * mid[i];
        return Normalize(d, level);
    }

    private static float[] MakeDoorOpen()
    {
        var rnd = new System.Random(11);
        var groan = MakeGroan(1.0f, 21, .7f);
        int start = (int)(Rate * .14f);
        int n = start + groan.Length; var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            if (t < .3f)
            {
                lp += (((float)rnd.NextDouble() * 2 - 1) - lp) * .2f;
                d[i] += .9f * Mathf.Sin(2 * Mathf.PI * (80f - 30f * t) * t) * Mathf.Exp(-t / .05f)   // 걸쇠가 풀리는 낮은 '철컥'
                      + .55f * lp * Mathf.Exp(-t / .01f);
            }
            if (i >= start) d[i] += groan[i - start];
        }
        return Normalize(d, .8f);
    }

    // 발소리: 뒤꿈치가 닿는 짧은 '탁'(걸러진 잡음 + 아주 짧은 저음) → 40ms 뒤 앞꿈치의 더 작은 '탁'
    private static float[] MakeStep(int seed)
    {
        var rnd = new System.Random(40 + seed);
        float tone = .85f + .3f * (float)rnd.NextDouble();
        int n = (int)(Rate * .14f); var d = new float[n]; float lp = 0, lp2 = 0;
        float toe = .038f + .01f * (float)rnd.NextDouble();
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            lp += (((float)rnd.NextDouble() * 2 - 1) - lp) * .28f * tone;
            lp2 += (lp - lp2) * .45f;
            float heel = Mathf.Exp(-t / .014f), front = t > toe ? .55f * Mathf.Exp(-(t - toe) / .01f) : 0;
            d[i] = lp2 * (heel + front) + .35f * Mathf.Sin(2 * Mathf.PI * 105f * tone * t) * Mathf.Exp(-t / .02f);
        }
        return Normalize(d, .7f);
    }

    private static float[] Resonate(float[] x, float freq, float r)
    {
        var y = new float[x.Length];
        float w = 2 * Mathf.PI * freq / Rate, a1 = 2 * r * Mathf.Cos(w), a2 = -r * r, y1 = 0, y2 = 0;
        for (int i = 0; i < x.Length; i++) { float v = x[i] * (1 - r) + a1 * y1 + a2 * y2; y2 = y1; y1 = v; y[i] = v; }
        return y;
    }

    private static float[] Normalize(float[] d, float level)
    {
        float peak = 1e-6f; foreach (var v in d) peak = Math.Max(peak, Math.Abs(v));
        float k = level / peak;
        for (int i = 0; i < d.Length; i++) d[i] *= k;
        // 끝이 '뚝' 끊기지 않게: 마지막 1/3(최대 0.08초)를 코사인 곡선으로 0까지 부드럽게 줄이고, 시작 2ms도 살짝 열어 준다
        int tail = Math.Min(d.Length / 3, (int)(Rate * .08f)), head = Math.Min(d.Length / 8, Rate / 500);
        for (int i = 0; i < tail; i++) d[d.Length - 1 - i] *= .5f - .5f * Mathf.Cos(Mathf.PI * i / tail);
        for (int i = 0; i < head; i++) d[i] *= i / (float)head;
        return d;

    }
}
