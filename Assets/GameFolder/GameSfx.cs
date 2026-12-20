using System;
using System.Collections.Generic;
using UnityEngine;

// 인게임(출격 후 배치도) 효과음. 메인 화면(MenuSfx)의 깨끗한 전자음과 달리, 버려진 연구소의 '현장음'(철문, 먼지 낀 바닥,
// 낡은 무전기 잡음) 느낌으로 만든다. 소리 파일 없이 코드로 계산하고(처음 쓸 때 한 번), 음량은 설정의 효과음 음량을 따른다.
// 맑게 오래 울리는 음(삐-)은 넣지 않는다: 울림은 모두 짧거나 넓은 대역으로만.
// 들어 보려면 Tools > Main Menu > Export Menu Sounds → Logs/Sfx-game-*.wav
public static class GameSfx
{
    private const int Rate = 44100;
    private static AudioSource source;
    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private static float lastHover = -1;
    private static int stepIndex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { source = null; Played = 0; lastHover = -1; stepIndex = 0; }

    /// <summary>지금까지 낸 인게임 효과음 수(검증용)</summary>
    public static int Played { get; private set; }

    // ---------- 배치도 ----------
    /// <summary>방을 골라 확대할 때: 낡은 카메라 서보가 '위잉' 하고 당겨지는 소리</summary>
    public static void Select() => Play("select", .22f);
    /// <summary>전체 보기로 물러날 때: 서보가 내려가는 소리</summary>
    public static void ZoomOut() => Play("zoomout", .18f);
    /// <summary>고를 수 있는 방에 마우스를 올릴 때: 아주 작은 무전 잡음(연달아 울리지 않게)</summary>
    public static void Hover()
    {
        if (Time.unscaledTime - lastHover < .09f) return;
        lastHover = Time.unscaledTime;
        Play("hover", .1f);
    }
    /// <summary>방문하기: 공압 미닫이문이 '치익' 열리고 '쿵' 멈춘다</summary>
    public static void DoorSlide() => Play("door", .38f);
    /// <summary>먼지와 잔해가 깔린 바닥을 걷는 발소리</summary>
    public static void Step() { Play("step" + (stepIndex++ % 4), .26f); }
    /// <summary>전투방에 처음 들어갔을 때: 낮고 긴장된 '둥-둥'</summary>
    public static void Combat() => Play("combat", .34f);
    /// <summary>특수방에 처음 들어갔을 때: 낮게 깔리는 기묘한 울림</summary>
    public static void Special() => Play("special", .3f);

    // ---------- 뒤지기 / 아이템 ----------
    /// <summary>뒤지는 소리: 0 = 철제(사물함·캐비닛·쓰레기통), 1 = 나무·상자(부품 상자·팔레트·책상), 2 = 잡동사니(선반·청소 카트)</summary>
    public static void Search(int material) => Play("search" + Mathf.Clamp(material, 0, 2), .4f);
    public static int Material(string spotName) => spotName switch
    {
        "개인 사물함" or "문서 캐비닛" or "철제 쓰레기통" => 0,
        "부품 상자" or "운반 팔레트" or "사무용 책상" => 1,
        _ => 2,
    };
    /// <summary>아이템을 찾았을 때: 집어 드는 소리 + 등급이 높을수록 길게 올라가는 음</summary>
    public static void ItemGet(int rarity) => Play("item" + Mathf.Clamp(rarity, 0, 3), .34f);
    /// <summary>빈손: 둔하게 '덜컥' + 내려가는 짧은 음</summary>
    public static void Empty() => Play("empty", .28f);
    /// <summary>이미 뒤진 곳을 다시 눌렀을 때: 작고 둔한 노크</summary>
    public static void AlreadySearched() => Play("already", .22f);
    /// <summary>열쇠를 찾았을 때: 열쇠 꾸러미가 짤랑이는 소리</summary>
    public static void Key() => Play("key", .34f);

    // ---------- 계단 ----------
    /// <summary>잠긴 계단 문: 철창이 덜컹덜컹 걸리는 소리</summary>
    public static void Locked() => Play("locked", .38f);
    /// <summary>계단을 올라갈 때: 철계단을 밟고 올라가는 발소리 + 위층 해치가 열리는 소리</summary>
    public static void Climb() => Play("climb", .36f);

    // ---------- 일시 정지 / 버튼 ----------
    public static void PauseOpen() => Play("pauseopen", .26f);
    public static void PauseClose() => Play("pauseclose", .22f);
    /// <summary>인게임 창의 버튼: 무전기 송신 스위치 같은 둔한 '착'</summary>
    public static void Press() => Play("press", .32f);
    /// <summary>아래 아이템 칸에 마우스를 올릴 때</summary>
    public static void SlotHover() => Play("slot", .12f);

    // ---------- 특수방 ----------
    /// <summary>템 합성방: 기계가 재료를 삼키고 돌아가다 '철컥' 멈춘다</summary>
    public static void Fuse() => Play("fuse", .38f);
    /// <summary>약물방: 주사기 '칙' + 몸이 반응하는 낮은 울림</summary>
    public static void Inject() => Play("inject", .32f);
    /// <summary>휴게실: 숨을 고르는 듯 부드럽게 부풀었다 가라앉는 소리</summary>
    public static void Heal() => Play("heal", .3f);
    /// <summary>통신실: 무전 연결 잡음</summary>
    public static void Radio() => Play("radio", .26f);
    /// <summary>도박장: 카드를 뒤집는 소리</summary>
    public static void Card() => Play("card", .34f);
    /// <summary>좋은 결과</summary>
    public static void Win() => Play("item2", .3f);
    /// <summary>나쁜 결과: 낮게 꺼지는 소리</summary>
    public static void Lose() => Play("lose", .32f);
    /// <summary>시간과 공간의 방: 1초마다 아주 작은 시계 소리</summary>
    public static void Clock() => Play("clock", .07f);
    /// <summary>해킹당함: 화면이 깨지는 디지털 잡음</summary>
    public static void Glitch() => Play("glitch", .4f);

    /// <summary>조합: 재료가 돌며 빛을 모으는 소리(점점 높아지고 거세짐)</summary>
    public static void FusionCharge() => Play("fcharge", .36f);
    /// <summary>조합: 합쳐지는 순간의 폭발</summary>
    public static void FusionBoom() => Play("fboom", .5f);

    public static readonly string[] Names =
    {
        "fcharge", "fboom",
        "fuse", "inject", "heal", "radio", "card", "lose", "clock", "glitch",
        "select", "zoomout", "hover", "door", "step0", "combat", "special", "search0", "search1", "search2",
        "item0", "item1", "item2", "item3", "empty", "already", "key", "locked", "climb", "pauseopen", "pauseclose", "press", "slot",
    };

    public static float[] Render(string name) => name switch
    {
        "select" => Servo(.2f, 190f, 300f),
        "zoomout" => Servo(.18f, 290f, 170f),
        "hover" => Static(.03f, 2, 1800f),
        "door" => MakeDoor(),
        "combat" => MakeCombat(),
        "special" => MakeSpecial(),
        "search0" => MakeMetalSearch(),
        "search1" => MakeWoodSearch(),
        "search2" => MakeRummage(),
        "empty" => MakeEmpty(),
        "already" => Knock(.08f, 150f, 5),
        "key" => MakeKeys(),
        "locked" => MakeLocked(),
        "climb" => MakeClimb(),
        "pauseopen" => Squelch(.16f, 9, false),
        "pauseclose" => Squelch(.11f, 10, true),
        "press" => MakePress(),
        "slot" => Static(.018f, 12, 1200f),
        "fuse" => MakeFuse(),
        "inject" => MakeInject(),
        "heal" => MakeHeal(),
        "radio" => MakeRadio(),
        "card" => MakeCard(),
        "lose" => MakeLose(),
        "clock" => Knock(.05f, 900f, 13),
        "glitch" => MakeGlitch(),
        "fcharge" => MakeFusionCharge(),
        "fboom" => MakeFusionBoom(),
        _ when name.StartsWith("step") => MakeStep(name[name.Length - 1] - '0'),
        _ when name.StartsWith("item") => MakeItem(name[name.Length - 1] - '0'),
        _ => new float[1],
    };

    private static void Play(string name, float volume)
    {
        if (!clips.TryGetValue(name, out var clip) || clip == null)
        {
            var data = Render(name);
            clip = AudioClip.Create("Game_" + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            clips[name] = clip;
        }
        if (source == null)
        {
            var go = new GameObject("GameSfx");
            UnityEngine.Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0f; source.priority = 8;
        }
        GameSettings.Initialize();
        source.PlayOneShot(clip, volume * GameSettings.Current.sfx);
        Played++;
    }

    // ---------- 만들기 ----------

    private static float N(System.Random r) => (float)r.NextDouble() * 2 - 1;
    private static float S(float f, float t) => Mathf.Sin(2 * Mathf.PI * f * t);

    private static float[] Servo(float sec, float from, float to)
    {
        var r = new System.Random(1); int n = (int)(Rate * sec); var d = new float[n]; float ph = 0, lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n, env = Mathf.Sin(Mathf.PI * t);
            float f = Mathf.Lerp(from, to, t * t * (3 - 2 * t));
            ph += f / Rate; ph -= Mathf.Floor(ph);
            lp += (N(r) - lp) * .1f;
            d[i] = env * ((ph * 2 - 1) * .35f + S(f * .5f, i / (float)Rate) * .4f + lp * .5f);
        }
        return Smooth(Normalize(d, .7f), .35f);
    }

    private static float[] Static(float sec, int seed, float center)
    {
        var r = new System.Random(seed); int n = (int)(Rate * sec); var x = new float[n];
        for (int i = 0; i < n; i++) { float t = i / (float)n; x[i] = N(r) * Mathf.Sin(Mathf.PI * t); }
        return Normalize(Resonate(x, center, .9f), .6f);
    }

    private static float[] Squelch(float sec, int seed, bool down)
    {
        var r = new System.Random(seed); int n = (int)(Rate * sec); var d = new float[n];
        var x = new float[n];
        for (int i = 0; i < n; i++) x[i] = N(r);
        var band = Resonate(x, down ? 1400f : 1900f, .88f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n, env = down ? (1 - t) * (1 - t) : Mathf.Min(1, t * 8) * (1 - t);
            d[i] = band[i] * env + .5f * S(down ? 70 : 90, i / (float)Rate) * Mathf.Exp(-i / (float)Rate / .02f);
        }
        return Normalize(d, .6f);
    }

    private static float[] MakePress()
    {
        var r = new System.Random(4); int n = (int)(Rate * .09f); var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate; lp += (N(r) - lp) * .3f;
            d[i] = lp * Mathf.Exp(-t / .006f) + .7f * S(95 - 200 * t, t) * Mathf.Exp(-t / .025f);
        }
        return Normalize(d, .7f);
    }

    private static float[] Knock(float sec, float f, int seed)
    {
        var r = new System.Random(seed); int n = (int)(Rate * sec); var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate; lp += (N(r) - lp) * .15f;
            d[i] = S(f, t) * Mathf.Exp(-t / .02f) + lp * Mathf.Exp(-t / .008f);
        }
        return Normalize(d, .6f);
    }

    // 공압 미닫이문: 치익(바람) → 문짝이 레일을 굴러가는 낮은 소리 → 끝에 닿는 '쿵'
    private static float[] MakeDoor()
    {
        var r = new System.Random(20); int n = (int)(Rate * .62f); var d = new float[n]; float hp = 0, prev = 0, lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, w = N(r);
            hp = .85f * (hp + w - prev); prev = w;                                   // 바람 소리(높은 쪽만)
            lp += (w - lp) * .03f;                                                    // 레일 구르는 낮은 소리
            float hiss = Mathf.Min(1, t / .03f) * Mathf.Exp(-t / .16f);
            float roll = t < .42f ? Mathf.Sin(Mathf.PI * t / .42f) : 0;
            float ct = t - .42f, clunk = ct > 0 ? S(68 - 30 * ct, ct) * Mathf.Exp(-ct / .07f) + lp * 3 * Mathf.Exp(-ct / .02f) : 0;
            d[i] = .35f * hp * hiss + 2.2f * lp * roll + .9f * clunk;
        }
        return Normalize(d, .8f);
    }

    // 먼지·잔해 바닥: 둔한 발 디딤 + 사각거리는 알갱이
    private static float[] MakeStep(int seed)
    {
        var r = new System.Random(60 + seed); float tone = .85f + .3f * (float)r.NextDouble();
        int n = (int)(Rate * .16f); var d = new float[n]; float lp = 0, lp2 = 0;
        var grit = new float[n];
        for (int k = 0; k < 14; k++) { int at = (int)(Rate * (.005f + .09f * (float)r.NextDouble())); if (at < n) grit[at] = N(r); }
        var crunch = Resonate(grit, 3000f * tone, .8f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate; lp += (N(r) - lp) * .2f * tone; lp2 += (lp - lp2) * .4f;
            d[i] = lp2 * Mathf.Exp(-t / .02f) + .3f * S(90 * tone, t) * Mathf.Exp(-t / .025f) + 2.5f * crunch[i];
        }
        return Normalize(d, .7f);
    }

    // 전투방: 낮은 '둥-둥'(맥박처럼 두 번) + 먼 금속 울림
    private static float[] MakeCombat()
    {
        var r = new System.Random(30); int n = (int)(Rate * .9f); var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate; lp += (N(r) - lp) * .02f;
            float a = t, b = t - .32f;
            float beat = S(52, a) * Mathf.Exp(-a / .14f) + (b > 0 ? .8f * S(48, b) * Mathf.Exp(-b / .2f) : 0);
            d[i] = Mathf.Clamp(beat * 1.6f, -1, 1) + 4f * lp * Mathf.Exp(-t / .5f);
        }
        return Normalize(d, .8f);
    }

    // 특수방: 살짝 어긋난 두 저음이 맥놀이하며 부풀었다 사라진다 + 바람 같은 잡음
    private static float[] MakeSpecial()
    {
        var r = new System.Random(31); int n = (int)(Rate * 1.3f); var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, u = t / 1.3f, env = Mathf.Sin(Mathf.PI * u); env *= env;
            lp += (N(r) - lp) * .04f;
            d[i] = env * (S(110, t) + S(116.5f, t) + .5f * S(165, t) + 3f * lp);
        }
        return Normalize(d, .6f);
    }

    // 철제 서랍·문: 레일을 긁는 거친 소리 → '철컹'
    private static float[] MakeMetalSearch()
    {
        var r = new System.Random(40); int n = (int)(Rate * .45f); var x = new float[n]; float grain = 0, target = 0; int next = 0;
        for (int i = 0; i < n; i++)
        {
            if (i >= next) { target = .3f + .7f * (float)r.NextDouble(); next = i + Rate / (40 + r.Next(40)); }
            grain += (target - grain) * .01f;
            float t = i / (float)Rate; x[i] = N(r) * grain * (t < .3f ? Mathf.Sin(Mathf.PI * t / .3f) : 0);
        }
        var scrape = Resonate(x, 1100f, .93f); var low = Resonate(x, 380f, .95f);
        var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, ct = t - .3f; lp += (N(r) - lp) * .25f;
            float clank = ct > 0 ? S(130, ct) * Mathf.Exp(-ct / .05f) + lp * Mathf.Exp(-ct / .012f) + .25f * (S(820, ct) + S(1290, ct)) * Mathf.Exp(-ct / .03f) : 0;
            d[i] = scrape[i] * 1.2f + low[i] + clank;
        }
        return Normalize(d, .75f);
    }

    // 나무 상자·책상: '툭' 두드림 + 종이·포장재가 바스락대는 소리
    private static float[] MakeWoodSearch()
    {
        var r = new System.Random(41); int n = (int)(Rate * .48f); var d = new float[n]; float hp = 0, prev = 0, lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, w = N(r); hp = .7f * (hp + w - prev); prev = w; lp += (w - lp) * .2f;
            float knock = S(190, t) * Mathf.Exp(-t / .03f) + lp * Mathf.Exp(-t / .01f);
            float k2 = t - .07f, knock2 = k2 > 0 ? .6f * (S(170, k2) * Mathf.Exp(-k2 / .03f)) : 0;
            float rustle = t > .1f ? hp * (.4f + .6f * Mathf.Abs(Mathf.Sin(t * 47 + Mathf.Sin(t * 13) * 3))) * Mathf.Sin(Mathf.PI * (t - .1f) / .38f) : 0;
            d[i] = knock + knock2 + .35f * rustle;
        }
        return Normalize(d, .75f);
    }

    // 선반·카트: 잡동사니를 들추는 자잘한 달그락
    private static float[] MakeRummage()
    {
        var r = new System.Random(42); int n = (int)(Rate * .5f); var x = new float[n];
        for (int k = 0; k < 9; k++)
        {
            int at = (int)(Rate * (.02f + .4f * (float)r.NextDouble())); float a = .4f + .6f * (float)r.NextDouble();
            for (int j = 0; j < Rate / 60 && at + j < n; j++) x[at + j] += N(r) * a * Mathf.Exp(-j / (Rate * .004f));
        }
        var hi = Resonate(x, 2300f, .85f); var mid = Resonate(x, 700f, .9f);
        var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = hi[i] + .8f * mid[i];
        return Normalize(d, .7f);
    }

    // 아이템: 집어 드는 '착' + 부드러운 삼각파로 올라가는 음(커먼 2음 → 레전더리 5음, 레전더리는 반짝임 추가)
    private static float[] MakeItem(int rarity)
    {
        float[] notes = { 330f, 392f, 494f, 587f, 659f };
        int count = 2 + rarity; float gap = .085f;
        int n = (int)(Rate * (gap * count + .35f)); var d = new float[n];
        var grab = MakePress();
        for (int i = 0; i < grab.Length && i < n; i++) d[i] += .5f * grab[i];
        var r = new System.Random(50 + rarity);
        for (int k = 0; k < count; k++)
        {
            float f = notes[Mathf.Min(k, notes.Length - 1)] * (k >= notes.Length ? 2 : 1);
            int at = (int)(Rate * (.04f + k * gap));
            for (int j = 0; at + j < n; j++)
            {
                float t = j / (float)Rate, ph = f * t; ph -= Mathf.Floor(ph);
                float tri = 1 - 4 * Mathf.Abs(ph - .5f);
                d[at + j] += .35f * tri * Mathf.Exp(-t / .12f) * Mathf.Min(1, t / .004f);
            }
        }
        if (rarity >= 3)
            for (int i = 0; i < n; i++) { float t = i / (float)Rate; d[i] += .06f * N(r) * Mathf.Exp(-Mathf.Abs(t - .4f) / .12f); }
        return Smooth(Normalize(d, .7f), .5f);
    }

    private static float[] MakeEmpty()
    {
        var r = new System.Random(51); int n = (int)(Rate * .3f); var d = new float[n]; float lp = 0, ph = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate; lp += (N(r) - lp) * .12f;
            float f = 220 - 180 * t; ph += f / Rate; ph -= Mathf.Floor(ph);
            float tri = 1 - 4 * Mathf.Abs(ph - .5f);
            d[i] = S(120, t) * Mathf.Exp(-t / .04f) + lp * Mathf.Exp(-t / .015f) + (t > .06f ? .3f * tri * Mathf.Exp(-(t - .06f) / .09f) : 0);
        }
        return Normalize(d, .65f);
    }

    // 열쇠 꾸러미: 짧은 금속성 '짤랑'들이 겹친다(어느 하나도 길게 울리지 않게)
    private static float[] MakeKeys()
    {
        var r = new System.Random(52); int n = (int)(Rate * .5f); var d = new float[n];
        for (int k = 0; k < 8; k++)
        {
            int at = (int)(Rate * (.01f + .3f * (float)r.NextDouble()));
            float f = 2600f + 2600f * (float)r.NextDouble(), a = .3f + .7f * (float)r.NextDouble(), dec = .025f + .035f * (float)r.NextDouble();
            for (int j = 0; at + j < n; j++)
            {
                float t = j / (float)Rate;
                d[at + j] += a * (S(f, t) + .6f * S(f * 1.47f, t) + .4f * S(f * 2.09f, t)) * Mathf.Exp(-t / dec) + a * .4f * N(r) * Mathf.Exp(-t / .002f);
            }
        }
        return Normalize(d, .6f);
    }

    // 잠긴 철창: '덜컹' 세 번(점점 약하게)
    private static float[] MakeLocked()
    {
        var r = new System.Random(53); int n = (int)(Rate * .42f); var d = new float[n];
        float[] at = { 0f, .1f, .22f }, amp = { 1f, .75f, .45f };
        for (int k = 0; k < 3; k++)
        {
            int s = (int)(Rate * at[k]); float lp = 0;
            for (int j = 0; s + j < n; j++)
            {
                float t = j / (float)Rate; lp += (N(r) - lp) * .3f;
                d[s + j] += amp[k] * (S(95, t) * Mathf.Exp(-t / .04f) + lp * Mathf.Exp(-t / .01f) + .2f * (S(610, t) + S(1030, t)) * Mathf.Exp(-t / .025f));
            }
        }
        return Normalize(d, .75f);
    }

    // 계단: 철계단을 밟는 소리 네 번(조금씩 높아짐) → 위층 해치가 '덜컥' 열린다
    private static float[] MakeClimb()
    {
        var r = new System.Random(54); int n = (int)(Rate * 1.35f); var d = new float[n];
        for (int k = 0; k < 4; k++)
        {
            int s = (int)(Rate * (.05f + k * .22f)); float f = 85 + k * 12, lp = 0;
            for (int j = 0; s + j < n && j < Rate * .2f; j++)
            {
                float t = j / (float)Rate; lp += (N(r) - lp) * .22f;
                d[s + j] += .8f * (S(f, t) * Mathf.Exp(-t / .03f) + lp * Mathf.Exp(-t / .012f) + .15f * S(f * 7.3f, t) * Mathf.Exp(-t / .02f));
            }
        }
        var door = MakeDoor();
        int at = (int)(Rate * .95f);
        for (int i = 0; i < door.Length && at + i < n; i++) d[at + i] += .7f * door[i];
        return Normalize(d, .75f);
    }

    // 합성기: 모터가 돌다 빨라지고(톱니파 + 잡음) → 끝에 '철컥'
    private static float[] MakeFuse()
    {
        var r = new System.Random(70); int n = (int)(Rate * .85f); var d = new float[n]; float ph = 0, lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, u = Mathf.Min(1, t / .65f);
            ph += (45f + 70f * u) / Rate; ph -= Mathf.Floor(ph);
            lp += (N(r) - lp) * .06f;
            float motor = t < .65f ? ((ph * 2 - 1) * .4f + lp * 2f) * Mathf.Sin(Mathf.PI * u) : 0;
            float ct = t - .65f, clunk = ct > 0 ? S(85, ct) * Mathf.Exp(-ct / .06f) + lp * 3f * Mathf.Exp(-ct / .015f) : 0;
            d[i] = motor + clunk;
        }
        return Smooth(Normalize(d, .75f), .4f);
    }

    private static float[] MakeInject()
    {
        var r = new System.Random(71); int n = (int)(Rate * .6f); var d = new float[n]; float hp = 0, prev = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, w = N(r); hp = .8f * (hp + w - prev); prev = w;
            float psst = t < .18f ? hp * Mathf.Min(1, t / .01f) * Mathf.Exp(-t / .07f) : 0;
            float bt = t - .15f, body = bt > 0 ? (S(70, bt) + .5f * S(105, bt)) * Mathf.Sin(Mathf.PI * Mathf.Min(1, bt / .45f)) : 0;
            d[i] = .5f * psst + .6f * body;
        }
        return Normalize(d, .7f);
    }

    private static float[] MakeHeal()
    {
        var r = new System.Random(72); int n = (int)(Rate * 1.1f); var d = new float[n]; float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, u = t / 1.1f, env = Mathf.Sin(Mathf.PI * u); env *= env;
            lp += (N(r) - lp) * .05f;
            d[i] = env * (S(196, t) * .5f + S(247, t) * .35f + S(294, t) * .25f + 2f * lp);
        }
        return Smooth(Normalize(d, .6f), .3f);
    }

    private static float[] MakeRadio()
    {
        var r = new System.Random(73); int n = (int)(Rate * .45f); var x = new float[n];
        for (int i = 0; i < n; i++) { float t = i / (float)n; x[i] = N(r) * (.4f + .6f * Mathf.Abs(Mathf.Sin(t * 37 + Mathf.Sin(t * 11) * 4))) * Mathf.Sin(Mathf.PI * t); }
        var band = Resonate(x, 1300f, .85f); var low = Resonate(x, 500f, .9f);
        var d = new float[n]; for (int i = 0; i < n; i++) d[i] = band[i] + .7f * low[i];
        return Normalize(d, .6f);
    }

    private static float[] MakeCard()
    {
        var r = new System.Random(74); int n = (int)(Rate * .22f); var d = new float[n]; float hp = 0, prev = 0, lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, w = N(r); hp = .6f * (hp + w - prev); prev = w; lp += (w - lp) * .3f;
            float swish = Mathf.Sin(Mathf.PI * Mathf.Min(1, t / .12f)) * (t < .12f ? 1 : 0);
            float st = t - .12f, slap = st > 0 ? lp * Mathf.Exp(-st / .012f) + .4f * S(160, st) * Mathf.Exp(-st / .02f) : 0;
            d[i] = .35f * hp * swish + slap;
        }
        return Normalize(d, .7f);
    }

    private static float[] MakeLose()
    {
        var r = new System.Random(75); int n = (int)(Rate * .6f); var d = new float[n]; float ph = 0, lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate; lp += (N(r) - lp) * .05f;
            float f = 140 * Mathf.Exp(-t * 1.6f) + 40; ph += f / Rate; ph -= Mathf.Floor(ph);
            float tri = 1 - 4 * Mathf.Abs(ph - .5f);
            d[i] = (tri * .6f + lp * 2f) * Mathf.Exp(-t / .3f) * Mathf.Min(1, t / .01f);
        }
        return Normalize(d, .65f);
    }

    // 디지털 잡음: 잘게 끊긴 잡음 조각과 낮은 웅웅거림이 무작위로 튄다
    private static float[] MakeGlitch()
    {
        var r = new System.Random(76); int n = (int)(Rate * 2.3f); var d = new float[n];
        int i = 0;
        while (i < n)
        {
            int len = Rate / (20 + r.Next(80)); float kind = (float)r.NextDouble(), f = 80 + 400 * (float)r.NextDouble(), hold = 0;
            for (int j = 0; j < len && i < n; j++, i++)
            {
                float t = i / (float)Rate;
                if (j % (2 + r.Next(6)) == 0) hold = N(r);                                 // 비트를 깎은 듯한 잡음
                d[i] = kind < .45f ? hold * .8f : kind < .75f ? Mathf.Sign(S(f, t)) * .5f : kind < .9f ? 0 : N(r) * .3f;
            }
        }
        var low = Smooth((float[])d.Clone(), .2f);
        for (int k = 0; k < n; k++) d[k] = .55f * d[k] + low[k];
        return Normalize(d, .6f);
    }

    // 조합 모으기(1.4초): 낮은 웅웅거림이 위로 휘어 올라가고, 바람 소리가 거세지며 맥박이 빨라진다
    private static float[] MakeFusionCharge()
    {
        var r = new System.Random(80); float sec = 1.4f; int n = (int)(Rate * sec); var d = new float[n]; float ph = 0, ph2 = 0, lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, u = t / sec;
            float f = 55 * Mathf.Pow(2, u * 2.3f);                          // 55Hz → 약 270Hz
            ph += f / Rate; ph -= Mathf.Floor(ph); ph2 += f * 1.005f / Rate; ph2 -= Mathf.Floor(ph2);
            lp += (N(r) - lp) * Mathf.Lerp(.02f, .25f, u);                    // 바람: 점점 밝아짐
            float pulse = .6f + .4f * Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(4, 22, u * u) * t);
            d[i] = (((ph * 2 - 1) + (ph2 * 2 - 1)) * .3f + lp * 1.6f * u) * pulse * Mathf.Pow(u, .6f);
        }
        return Smooth(Normalize(d, .7f), .45f);
    }

    // 조합 폭발(1.6초): 아주 낮은 '쿵' + 터지는 잡음 + 은은하게 반짝이며 사라지는 화음
    private static float[] MakeFusionBoom()
    {
        var r = new System.Random(81); float sec = 1.6f; int n = (int)(Rate * sec); var d = new float[n]; float lp = 0, lp2 = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate, w = N(r);
            lp += (w - lp) * .35f; lp2 += (w - lp2) * .04f;
            float boom = S(48 - 20 * t, t) * Mathf.Exp(-t / .35f) * 1.2f + lp2 * 3f * Mathf.Exp(-t / .25f);
            float crack = lp * Mathf.Exp(-t / .05f);
            float shine = (S(523, t) + S(659, t) * .8f + S(784, t) * .6f + S(1047, t) * .3f) * .12f * Mathf.Min(1, t / .05f) * Mathf.Exp(-t / .5f);
            d[i] = Mathf.Clamp(boom, -1, 1) + crack + shine;
        }
        return Normalize(d, .8f);
    }

    // ---------- 도구 ----------

    private static float[] Resonate(float[] x, float freq, float r)
    {
        var y = new float[x.Length];
        float w = 2 * Mathf.PI * freq / Rate, a1 = 2 * r * Mathf.Cos(w), a2 = -r * r, y1 = 0, y2 = 0;
        for (int i = 0; i < x.Length; i++) { float v = x[i] * (1 - r) + a1 * y1 + a2 * y2; y2 = y1; y1 = v; y[i] = v; }
        return y;
    }

    private static float[] Smooth(float[] d, float k)
    {
        float y = 0; for (int i = 0; i < d.Length; i++) { y += (d[i] - y) * k; d[i] = y; }
        return d;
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
