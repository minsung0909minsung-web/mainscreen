using System;
using System.Threading.Tasks;
using UnityEngine;

// 철문 전환에 쓰는 그림과 소리를 코드로 만든다. 계산은 게임 시작 시 백그라운드 스레드에서 미리 해 둔다.
//  그림: 가장자리가 톱니처럼 맞물리는 방폭문 두 짝 (1920x1080 기준). 들어간 강판, 튀어나온 보강 빔,
//        음영 볼트, 닳은 경고 줄무늬, 얼룩/긁힘, 위아래로 어두워지는 조명.
//  소리: 육중한 모터/기어가 굴러오는 소리, 초저음 충돌 + 긴 금속 울림 + 잠금 걸쇠 + 큰 공간 잔향.
public static class DoorArt
{
    // Reach: 화면 가운데에서 바깥쪽으로 덮는 폭(21:9 화면까지 덮도록 1280). 문은 가운데 기준으로 고정 폭이라
    // 화면 비율이 달라도 톱니가 정확히 맞물린다.
    public const int Height = 1080, Reach = 1280, Teeth = 56, Period = 216, Margin = 4;
    public const int Inner = Teeth + Margin;               // 텍스처에서 가운데선 너머로 나가는 폭
    public const int DoorWidth = Reach + Inner;             // 한 짝 텍스처 너비
    public const int Rate = 44100;

    public sealed class Data
    {
        public Color32[] left, right;
        public float[] rumble, slam, hiss;
    }

    private static Task<Data> task;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Prewarm() { Begin(); }

    public static void Begin() { if (task == null) task = Task.Run(Build); }

    /// <summary>계산이 끝날 때까지 기다린 뒤 결과를 준다(보통 이미 끝나 있다).</summary>
    public static Data Get() { Begin(); return task.Result; }

    private static Data Build() => new Data
    {
        left = Paint(false), right = Paint(true),
        rumble = Rumble(), slam = Slam(), hiss = Hiss(),
    };

    // 맞물림 경계: 화면 가운데에서 좌우로 Teeth 만큼 지그재그 (위쪽 기준 ty)
    public static float Edge(float ty)
    {
        float t = ty / Period + .25f; t -= Mathf.Floor(t);
        return Teeth * (4f * Mathf.Abs(t - .5f) - 1f);
    }

    // ───────────── 그림 ─────────────
    private static uint Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144269);
            h = (h ^ (h >> 13)) * 1274126177u; return h ^ (h >> 16);
        }
    }
    private static float H01(int x, int y, int seed) => (Hash(x, y, seed) & 0xFFFF) / 65535f;
    private static float Smooth(float t) => t * t * (3f - 2f * t);
    private static float ValueNoise(float x, float y, int seed)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = Smooth(x - xi), fy = Smooth(y - yi);
        float a = H01(xi, yi, seed), b = H01(xi + 1, yi, seed), c = H01(xi, yi + 1, seed), d = H01(xi + 1, yi + 1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
    private static float Fbm(float x, float y, int seed)
    {
        float sum = 0f, amp = .5f;
        for (int o = 0; o < 4; o++) { sum += ValueNoise(x, y, seed + o * 31) * amp; x *= 2.03f; y *= 2.03f; amp *= .5f; }
        return sum / .9375f;
    }

    private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    private static float SmoothStep(float a, float b, float v) { float t = Clamp01((v - a) / (b - a)); return t * t * (3f - 2f * t); }

    private static readonly int[] Beams = { 216, 540, 864 };
    private const int BeamHalf = 36, BoltR = 13;

    private static Color32[] Paint(bool right)
    {
        // 저해상도 얼룩 지도 (1/4) — 큰 얼룩/녹/그을음
        const int gs = 4;
        int gw = 2 * DoorWidth / gs + 2, gh = Height / gs + 2;
        var grime = new float[gw * gh];
        var rust = new float[gw * gh];
        for (int y = 0; y < gh; y++)
            for (int x = 0; x < gw; x++)
            {
                grime[y * gw + x] = Fbm(x * gs / 260f, y * gs / 260f, 11);
                rust[y * gw + x] = Fbm(x * gs / 90f, y * gs / 140f, 57);
            }
        float Sample(float[] map, int X, int ty)
        {
            float fx = X / (float)gs, fy = ty / (float)gs; int xi = (int)fx, yi = (int)fy; fx -= xi; fy -= yi;
            float a = map[yi * gw + xi], b = map[yi * gw + xi + 1], c = map[(yi + 1) * gw + xi], d = map[(yi + 1) * gw + xi + 1];
            return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
        }

        var px = new Color32[DoorWidth * Height];
        for (int y = 0; y < Height; y++)
        {
            int ty = Height - 1 - y;                 // 위쪽 기준 좌표
            float e = Edge(ty);
            // 한 줄짜리 가로 긁힘
            for (int x = 0; x < DoorWidth; x++)
            {
                int X = right ? x + DoorWidth : x;                       // 얼룩 지도용 좌표(두 짝이 다른 무늬)
                float d = right ? x - (Inner + e) + 2f : (Reach + e) - x; // 맞물림 경계에서 안쪽으로의 거리
                if (d < -1f) { px[y * DoorWidth + x] = new Color32(0, 0, 0, 0); continue; }
                float o = right ? DoorWidth - 1 - x : x;                  // 문짝 바깥 끝에서의 거리
                float g = Sample(grime, X, ty), r = Sample(rust, X, ty);
                float fine = H01(X, ty, 3), streak = H01(X, 0, 9) * .5f + H01(X / 3, ty / 40, 21) * .5f;

                // 기본 강철 (거무튀튀한 건메탈 + 세로 결)
                float cr = 46f, cg = 49f, cb = 54f;
                float tone = .78f + .38f * g + (streak - .5f) * .08f + (fine - .5f) * .05f;
                float shade = 1f; // 조명/음영 배율

                if (d < 3f) { cr = 150; cg = 146; cb = 140; tone = .9f + .2f * g; }                 // 가장자리 반사광
                else if (d < 12f) { cr = 16; cg = 17; cb = 19; tone = 1f; }                         // 테두리 홈
                else if (d < 64f)
                {
                    // 경고 줄무늬 (닳아서 군데군데 강철이 드러남)
                    float s = (ty + X) / 58f; s -= Mathf.Floor(s);
                    bool yellow = s < .5f;
                    float wear = Fbm(X / 18f, ty / 18f, 77);
                    if (wear > .62f + .1f * g) { cr = 70; cg = 70; cb = 72; tone = .7f + .3f * fine; }
                    else if (yellow) { cr = 196; cg = 148; cb = 28; tone = .62f + .3f * g - .15f * r; }
                    else { cr = 24; cg = 23; cb = 22; tone = 1f; }
                    if (d < 15f || d > 61f) shade *= .55f;                                           // 띠 경계
                }
                else if (d < 78f) { cr = 20; cg = 21; cb = 24; tone = 1f; if (d > 75f) { shade = 2.6f; } } // 홈 + 윗면 반사
                else
                {
                    // 판넬 영역
                    int beam = -1;
                    foreach (int bc in Beams) if (Mathf.Abs(ty - bc) <= BeamHalf) { beam = bc; break; }
                    if (o < 30f)
                    {
                        cr = 30; cg = 32; cb = 35; tone = .85f + .3f * g;                            // 바깥 레일
                        if (o > 26f) shade = 1.9f;
                    }
                    else if (beam >= 0)
                    {
                        // 튀어나온 보강 빔
                        float dy = ty - beam;
                        cr = 66; cg = 70; cb = 76; tone = .8f + .35f * g;
                        if (dy < -BeamHalf + 3) shade = 1.9f;                                        // 윗면 빛
                        else if (dy > BeamHalf - 6) shade = .45f;                                    // 아랫면 그림자
                        else shade = 1.05f - .25f * (dy + BeamHalf) / (2f * BeamHalf);
                        // 볼트
                        if (d > 150f)
                        {
                            float oi = Mathf.Round((o - 64f) / 92f) * 92f + 64f;
                            float bx = right ? DoorWidth - 1 - oi : oi;
                            float dx = x - bx, dist = Mathf.Sqrt(dx * dx + dy * dy);
                            if (dist < BoltR + 3 && dist >= BoltR) shade *= .45f;                    // 볼트 그림자 링
                            else if (dist < BoltR)
                            {
                                cr = 92; cg = 95; cb = 100; tone = .85f + .25f * g;
                                shade = 1f + .55f * (-dx - dy) / (BoltR * 1.41f);                    // 왼쪽 위에서 오는 빛
                                if (dist < 5f) shade *= .7f;                                         // 가운데 육각 홈
                            }
                        }
                    }
                    else
                    {
                        // 빔 아래로 떨어지는 그림자
                        foreach (int bc in Beams) { float below = ty - (bc + BeamHalf); if (below > 0 && below < 16) shade *= .45f + .55f * below / 16f; }
                        // 들어간 강판: 빔 사이, 레일과 경고띠 사이
                        int top = 0, bottom = Height;
                        foreach (int bc in Beams) { if (bc + BeamHalf < ty) top = bc + BeamHalf; else if (bc - BeamHalf > ty) { bottom = bc - BeamHalf; break; } }
                        float pt = ty - (top + 18), pb = (bottom - 18) - ty, po = o - 50f, pd = d - 100f;
                        if (pt >= 0 && pb >= 0 && po >= 0 && pd >= 0)
                        {
                            cr = 38; cg = 41; cb = 46; tone = .7f + .5f * g;
                            const float bevel = 6f;
                            // 화면 왼쪽/위가 그늘, 오른쪽/아래가 빛 (들어간 판)
                            float leftSide = right ? pd : po, rightSide = right ? po : pd;
                            if (pt < bevel) shade = .4f;
                            else if (leftSide < bevel) shade = .55f;
                            else if (pb < bevel) shade = 1.7f;
                            else if (rightSide < bevel) shade = 1.45f;
                            // 대각선 긁힘
                            float sc = (x * .8f + ty * .35f) / 7f;
                            if (H01((int)sc, ty / 90, 101) > .985f && fine > .3f) shade *= 1.35f;
                        }
                        else { cr = 54; cg = 57; cb = 62; tone = .8f + .3f * g; }                     // 판 둘레 프레임
                    }
                }

                // 녹/그을음, 아래로 갈수록 더러워짐
                float rustAmt = SmoothStep(.6f, .85f, r) * (.4f + .6f * SmoothStep(500f, 1080f, ty));
                cr = Mathf.Lerp(cr, 92f, rustAmt * .55f); cg = Mathf.Lerp(cg, 58f, rustAmt * .55f); cb = Mathf.Lerp(cb, 40f, rustAmt * .55f);
                float light = .62f + .38f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(ty / (float)Height)) - .12f * (1f - Mathf.Clamp01((o - (Reach - 960)) / 960f));
                float k = tone * shade * light;
                float a = Clamp01(d + 1f);
                px[y * DoorWidth + x] = new Color32(B(cr * k), B(cg * k), B(cb * k), (byte)(a * 255f));
            }
        }
        return px;
    }
    private static byte B(float v) => (byte)(v < 0f ? 0f : v > 255f ? 255f : v);

    // ───────────── 소리 ─────────────
    private static float Sat(float x, float drive) => (float)(Math.Tanh(x * drive) / Math.Tanh(drive));
    private static float[] Normalize(float[] d, float level)
    {
        float peak = 1e-4f; foreach (float v in d) peak = Math.Max(peak, Math.Abs(v));
        for (int i = 0; i < d.Length; i++) d[i] = d[i] / peak * level;
        return d;
    }

    // 큰 공간 느낌의 간단한 잔향 (Schroeder: 콤 4개 + 올패스 2개)
    private static void Reverb(float[] d, float mix, float feedback)
    {
        int[] combs = { 1687, 1601, 2053, 2251 }; int[] alls = { 347, 113 };
        var wet = new float[d.Length];
        foreach (int len in combs)
        {
            var buf = new float[len]; int p = 0; float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float y = buf[p]; lp = y * .55f + lp * .45f;           // 고역을 깎아 어두운 잔향
                buf[p] = d[i] + lp * feedback; p = (p + 1) % len;
                wet[i] += y * .25f;
            }
        }
        foreach (int len in alls)
        {
            var buf = new float[len]; int p = 0;
            for (int i = 0; i < wet.Length; i++)
            {
                float b = buf[p], x = wet[i]; float y = -x + b; buf[p] = x + b * .5f; p = (p + 1) % len; wet[i] = y;
            }
        }
        for (int i = 0; i < d.Length; i++) d[i] += wet[i] * mix;
    }

    // 무거운 문이 모터와 기어로 끌려오는 소리 (닫히는 0.75초)
    private static float[] Rumble()
    {
        var rnd = new System.Random(11);
        int n = (int)(Rate * .85f); var d = new float[n];
        float l1 = 0, l2 = 0, bp1 = 0, bp2 = 0, phase = 0;
        float nextClank = .02f; int clankStart = -100000; float clankAmp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, prog = Math.Min(1f, t / .75f);
            float w = (float)rnd.NextDouble() * 2f - 1f;
            l1 += .0085f * (w - l1); l2 += .0085f * (l1 - l2);                       // ~60Hz 이하 초저음
            float sub = l2 * 14f;
            phase += (38f + 34f * prog) / Rate; phase -= (float)Math.Floor(phase);   // 모터 톱니파 (점점 빨라짐)
            float motor = (phase * 2f - 1f) * .22f + (float)Math.Sin(phase * 2 * Math.PI) * .3f;
            bp1 += .12f * (w - bp1); bp2 += .03f * (bp1 - bp2);                      // 금속이 갈리는 소리
            float grind = (bp1 - bp2) * (.4f + .6f * (float)rnd.NextDouble()) * prog * 1.2f;
            if (t >= nextClank)                                                       // 기어 이빨이 걸리는 '덜컥'
            {
                clankStart = i; clankAmp = .5f + .5f * (float)rnd.NextDouble();
                nextClank = t + (.11f - .065f * prog) * (.8f + .4f * (float)rnd.NextDouble());
            }
            float ct = (i - clankStart) / (float)Rate;
            float clank = ct < .05f ? ((float)Math.Sin(2 * Math.PI * 150 * ct) * .8f + w * .35f) * (float)Math.Exp(-ct * 70) * clankAmp : 0f;
            float env = Math.Min(1f, t / .08f) * (.5f + .5f * prog) * Math.Min(1f, (.85f - t) / .05f);
            d[i] = (sub + motor * .5f + grind + clank) * env;
        }
        Reverb(d, .25f, .7f);
        Normalize(d, 1f);
        for (int i = 0; i < n; i++) d[i] = Sat(d[i], 1.2f);
        return Normalize(d, .75f);
    }

    // '쾅—': 초저음 충격 + 몸통 충돌 + 긴 금속 울림 + 잠금 걸쇠 3번 + 잔향 (3초)
    private static float[] Slam()
    {
        var rnd = new System.Random(23);
        int n = (int)(Rate * 3f); var d = new float[n];
        float[] f = { 82f, 131f, 219f, 334f, 487f, 706f, 1013f };
        float[] decay = { 1.1f, 1.4f, 1.9f, 2.5f, 3.2f, 4.2f, 5.6f };
        float[] clacks = { .17f, .245f, .29f };
        float body = 0, body2 = 0, hpPrev = 0, subPhase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, w = (float)rnd.NextDouble() * 2f - 1f;
            float subF = 34f + 62f * (float)Math.Exp(-t * 16f);
            subPhase += subF / Rate;
            float sub = (float)Math.Sin(2 * Math.PI * subPhase) * (float)Math.Exp(-t * 3.2f) * 1.5f;
            body += .05f * (w - body); body2 += .05f * (body - body2);
            float thud = body2 * 14f * (float)Math.Exp(-t * 11f);
            float hp = w - hpPrev; hpPrev = w;
            float crack = hp * (float)Math.Exp(-t * 70f) * .6f;
            float ring = 0f;
            for (int p = 0; p < f.Length; p++)
            {
                float env = (float)Math.Exp(-t * decay[p]) / (1f + p * .55f);
                ring += ((float)Math.Sin(2 * Math.PI * f[p] * t + p) + (float)Math.Sin(2 * Math.PI * f[p] * 1.0045f * t)) * .5f * env;
            }
            float lock_ = 0f;
            foreach (float c in clacks)
            {
                float ct = t - c; if (ct < 0f || ct > .08f) continue;
                lock_ += ((float)Math.Sin(2 * Math.PI * 410 * ct) * .7f + (float)Math.Sin(2 * Math.PI * 1260 * ct) * .35f + w * .4f) * (float)Math.Exp(-ct * 55f) * .45f;
            }
            d[i] = sub + thud + crack + ring * .5f * Math.Min(1f, t / .004f) + lock_;
        }
        Reverb(d, .45f, .82f);
        for (int i = 0; i < n; i++) d[i] = Sat(d[i], 1.4f);
        int tail = Rate / 5; for (int i = 0; i < tail; i++) d[n - 1 - i] *= i / (float)tail;
        return Normalize(d, .97f);
    }

    // 잠금이 풀리는 무거운 공압 소리 (옵션)
    private static float[] Hiss()
    {
        var rnd = new System.Random(5);
        int n = (int)(Rate * .9f); var d = new float[n]; float prev = 0, low = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, w = (float)rnd.NextDouble() * 2f - 1f;
            float hp = w - prev * .75f; prev = w; low += .01f * (w - low);
            float env = Math.Min(1f, t / .02f) * (float)Math.Exp(-t * 4f);
            float clunk = t < .09f ? ((float)Math.Sin(2 * Math.PI * 60 * t) + low * 10f) * (1f - t / .09f) : 0f;
            d[i] = hp * env * .35f + clunk;
        }
        Reverb(d, .3f, .7f);
        return Normalize(d, .7f);
    }
}
