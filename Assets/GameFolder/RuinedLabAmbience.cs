using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// 시작 화면(SampleScene)의 "무너진 연구실" 분위기 소리.
//  - 바람: 깨진 벽 틈으로 들어오는 돌풍 + 휘파람 같은 울림 (끊김 없이 실시간 합성)
//  - 형광등 웅웅거림: 고장 난 조명처럼 불규칙하게 켜졌다 꺼짐
//  - 전기 스파크: 끊어진 전선에서 '파지직' 튀는 소리 (무작위 간격, 좌우 위치 랜덤)
// 오디오 파일 없이 코드로 소리를 만든다. 바람/웅웅거림은 BGM 음량, 스파크는 SFX 음량을 따른다.
// 씬에 이 컴포넌트가 없으면 SampleScene이 열릴 때 자동으로 하나 만든다. 값을 바꾸고 싶으면
// SampleScene의 빈 오브젝트에 직접 추가해 Inspector에서 조절하면 된다(그러면 자동 생성은 건너뜀).
public class RuinedLabAmbience : MonoBehaviour
{
    public const string SceneName = "SampleScene";

    [Header("Wind")]
    [Range(0, 1)] public float windVolume = .55f;
    [Tooltip("돌풍이 세졌다 약해지는 평균 주기(초)")]
    public float gustPeriod = 4f;
    [Range(0, 1)] public float howlAmount = .35f;

    [Header("Broken light hum")]
    [Range(0, 1)] public float humVolume = .08f;

    [Header("Electric sparks")]
    [Range(0, 1)] public float sparkVolume = .7f;
    public Vector2 sparkInterval = new Vector2(1.2f, 5.5f);
    [Range(0, 1)] public float burstChance = .35f;

    [Header("Fade")]
    public float fadeInSeconds = 2.5f;

    private AudioSource windSource, sparkSource;
    private AudioClip[] sparkClips;
    private float fade, fadeTarget = 1f;

    // 오디오 스레드에서 읽는 값들 (메인 스레드에서만 쓴다)
    private volatile float liveWind, liveHum, liveHowl, liveGust;
    private int sampleRate;
    private uint rng = 0x9E3779B9u;
    // 필터 상태 (오디오 스레드 전용)
    private float lowA0, lowA1, lowB0, lowB1, svfLow, svfBand, gust, gustTarget, howlFreq = 420f, howlTarget = 420f;
    private float humPhase, humLevel, humTarget;
    private int gustCountdown, humCountdown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneName || FindFirstObjectByType<RuinedLabAmbience>() != null) return;
        var go = new GameObject("RuinedLabAmbience");
        SceneManager.MoveGameObjectToScene(go, scene); // 씬이 바뀌면 함께 사라진다
        go.AddComponent<RuinedLabAmbience>();
    }

    private void Awake()
    {
        GameSettings.Initialize();
        sampleRate = AudioSettings.outputSampleRate;
        // 리스너가 없으면 별도 오브젝트에 붙인다(이 오브젝트에 붙이면 아래 필터가 전체 소리를 덮어쓴다).
        if (FindFirstObjectByType<AudioListener>() == null)
        {
            var ears = new GameObject("AmbienceListener", typeof(AudioListener));
            ears.transform.SetParent(transform, false);
        }

        // 바람/웅웅거림: 클립 없이 OnAudioFilterRead로 계속 생성
        windSource = gameObject.AddComponent<AudioSource>();
        windSource.playOnAwake = false; windSource.loop = true; windSource.spatialBlend = 0f;
        windSource.Play();

        sparkSource = gameObject.AddComponent<AudioSource>();
        sparkSource.playOnAwake = false; sparkSource.spatialBlend = 0f;
        sparkClips = new AudioClip[6];
        for (int i = 0; i < sparkClips.Length; i++) sparkClips[i] = MakeSparkClip(i, 1000 + i * 7919);

        SceneDoorTransition.Closing += FadeOut;
        StartCoroutine(SparkLoop());
    }

    private void OnDestroy() { SceneDoorTransition.Closing -= FadeOut; }

    // 문이 닫히기 시작하면 바깥 소리를 줄인다.
    private void FadeOut() { fadeTarget = 0f; }

    private void Update()
    {
        float rate = fadeTarget > fade ? 1f / Mathf.Max(.01f, fadeInSeconds) : 2.5f;
        fade = Mathf.MoveTowards(fade, fadeTarget, Time.unscaledDeltaTime * rate);
        var s = GameSettings.Current;
        liveWind = windVolume * s.bgm * fade;
        liveHum = humVolume * s.bgm * fade;
        liveHowl = howlAmount;
        liveGust = Mathf.Max(.5f, gustPeriod);
        sparkSource.volume = sparkVolume * s.sfx * fade;
    }

    private IEnumerator SparkLoop()
    {
        yield return new WaitForSecondsRealtime(Random.Range(.6f, 1.8f));
        while (true)
        {
            int count = Random.value < burstChance ? Random.Range(2, 4) : 1;
            for (int i = 0; i < count; i++)
            {
                sparkSource.panStereo = Random.Range(-.85f, .85f);
                sparkSource.pitch = Random.Range(.85f, 1.2f);
                sparkSource.PlayOneShot(sparkClips[Random.Range(0, sparkClips.Length)], Random.Range(.55f, 1f));
                yield return new WaitForSecondsRealtime(Random.Range(.08f, .35f));
            }
            yield return new WaitForSecondsRealtime(Random.Range(sparkInterval.x, Mathf.Max(sparkInterval.x, sparkInterval.y)));
        }
    }

    // ───────────── 바람 + 웅웅거림 합성 (오디오 스레드) ─────────────
    private float Noise()
    {
        rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
        return (rng & 0xFFFFFF) / (float)0x800000 - 1f;
    }
    private float Rand01() => (Noise() + 1f) * .5f;

    private void OnAudioFilterRead(float[] data, int channels)
    {
        float wind = liveWind, hum = liveHum, howlMix = liveHowl, period = liveGust;
        if (wind <= 0f && hum <= 0f) { System.Array.Clear(data, 0, data.Length); return; }
        float fs = sampleRate;
        for (int i = 0; i < data.Length; i += channels)
        {
            // 돌풍 세기: 몇 초마다 새 목표값을 잡고 천천히 따라간다
            if (--gustCountdown <= 0)
            {
                gustCountdown = (int)(fs * period * (.4f + Rand01()));
                gustTarget = .25f + .75f * Rand01() * Rand01() + (Rand01() < .2f ? .35f : 0f);
                howlTarget = 300f + 450f * Rand01();
            }
            gust += (gustTarget - gust) * (1.6f / fs);
            howlFreq += (howlTarget - howlFreq) * (.8f / fs);

            // 깨진 틈으로 들어오는 '쉬익' 성분: 세기에 따라 컷오프가 열리는 저역 필터 노이즈
            float cutoff = 180f + 900f * gust;
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / fs);
            float b = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff * .25f / fs);
            float n0 = Noise(), n1 = Noise();
            lowA0 += a * (n0 - lowA0); lowB0 += b * (lowA0 - lowB0);
            lowA1 += a * (n1 - lowA1); lowB1 += b * (lowA1 - lowB1);
            float rushL = (lowA0 - lowB0 * .6f), rushR = (lowA1 - lowB1 * .6f);

            // 휘파람 울림: 공명이 강한 상태변수 필터
            float f = 2f * Mathf.Sin(Mathf.PI * howlFreq / fs);
            float high = (n0 + n1) * .5f - svfLow - .06f * svfBand;
            svfBand += f * high; svfLow += f * svfBand;
            float howl = svfBand * .05f * howlMix * gust * gust;

            float w = wind * gust;
            float left = (rushL * 1.9f + howl) * w, right = (rushR * 1.9f + howl) * w;

            // 고장 난 형광등: 120Hz 웅웅 + 배음, 불규칙하게 깜빡
            if (--humCountdown <= 0)
            {
                bool flicker = Rand01() < .35f;
                humCountdown = (int)(fs * (flicker ? .03f + .12f * Rand01() : .8f + 3f * Rand01()));
                humTarget = flicker ? Rand01() * .4f : (Rand01() < .85f ? 1f : 0f);
            }
            humLevel += (humTarget - humLevel) * (60f / fs);
            humPhase += 120f / fs; if (humPhase > 1f) humPhase -= 1f;
            float saw = humPhase * 2f - 1f;
            float buzz = (Mathf.Sin(humPhase * 2f * Mathf.PI) * .6f + saw * .25f + Noise() * .05f) * humLevel * hum;

            left += buzz; right += buzz;
            if (channels >= 2) { data[i] = left; data[i + 1] = right; for (int c = 2; c < channels; c++) data[i + c] = 0f; }
            else data[i] = (left + right) * .5f;
        }
    }

    // ───────────── 스파크 클립 생성 ─────────────
    // 짧은 '틱틱' 크랙클 여러 개 + 가끔 '지지직' 아크 방전.
    private static AudioClip MakeSparkClip(int index, int seed)
    {
        const int rate = 44100;
        var random = new System.Random(seed);
        float R() => (float)random.NextDouble();
        bool arc = index % 3 == 2;
        float length = arc ? .45f + R() * .35f : .18f + R() * .3f;
        var samples = new float[(int)(rate * length)];

        // 크랙클: 1~8ms 노이즈 폭발이 불규칙 간격으로
        float t = R() * .01f;
        while (t < length - .01f)
        {
            int start = (int)(t * rate), len = (int)(rate * (.001f + R() * .007f));
            float amp = .35f + R() * .65f, decay = 3f / Mathf.Max(1, len);
            for (int k = 0; k < len && start + k < samples.Length; k++)
                samples[start + k] += ((float)random.NextDouble() * 2f - 1f) * amp * Mathf.Exp(-k * decay);
            t += .004f + R() * R() * .06f;
        }
        // 아크: 120Hz로 떨리는 거친 노이즈 지지직
        if (arc)
        {
            int start = (int)(rate * .02f), len = (int)(rate * (length * .7f));
            for (int k = 0; k < len && start + k < samples.Length; k++)
            {
                float time = k / (float)rate;
                float env = Mathf.Sin(Mathf.PI * k / len) * (.6f + .4f * Mathf.Sin(time * 2f * Mathf.PI * 7f));
                float mod = Mathf.Abs(Mathf.Sin(time * 2f * Mathf.PI * 120f));
                samples[start + k] += ((float)random.NextDouble() * 2f - 1f) * mod * env * .45f;
            }
        }
        // 고역 강조(1차 차분) 후 정규화
        float prev = 0f, peak = .0001f;
        for (int k = 0; k < samples.Length; k++)
        {
            float x = samples[k]; samples[k] = x - prev * .85f; prev = x;
            peak = Mathf.Max(peak, Mathf.Abs(samples[k]));
        }
        for (int k = 0; k < samples.Length; k++) samples[k] = samples[k] / peak * .9f;
        // 끝 클릭 방지
        int tail = Mathf.Min(220, samples.Length);
        for (int k = 0; k < tail; k++) samples[samples.Length - 1 - k] *= k / (float)tail;

        var clip = AudioClip.Create("Spark" + index, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
