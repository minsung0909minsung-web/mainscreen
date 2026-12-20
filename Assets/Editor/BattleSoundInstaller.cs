using UnityEditor;
using UnityEngine;

// 받은 효과음(Assets/Battle/Art/Audio/Skills)을 전투 스킬에 연결한다. 다시 실행해도 같은 결과.
// Tools > Main Menu > Install Battle Sounds
public static class BattleSoundInstaller
{
    private const string Folder = "Assets/Battle/Art/Audio/Skills/", Skills = "Assets/Battle/Data/Skills/";

    // 스킬 파일 → 효과음 (스킬 이름 순서: 1·2·3단계 카드, 4 = 궁극기)
    private static readonly (string skill, string sound)[] Map =
    {
        ("ChaIseol_1", "ChaIseol_Slash"),     // 베기 → 베기
        ("ChaIseol_2", "ChaIseol_Buff"),      // 무기 강화 → 강화
        ("ChaIseol_3", "ChaIseol_Blade"),     // 비검 → 차이설 검
        ("ChaIseol_4", "ChaIseol_Ultimate"),  // 달빛 참격 → 차이설 궁
        ("Clock_1", "Clock_Stab"),            // 시간 타격 → 시계 꽂기
        ("Clock_2", "Clock_Wind"),            // 시간 왜곡 → 시계 감기
        ("Clock_3", "Clock_Stab"),            // 시간 강탈 → 시계 꽂기
        ("Clock_4", "Clock_Burst"),           // 시간의 끝 → 시계 터지기
        ("Turtle_1", "Turtle_Punch"),         // 강철의 타격 → 토드 펀치
        ("Turtle_2", "Turtle_ShieldUp"),      // 등껍질 방어 → 토드 방패 활성화
        ("Turtle_3", "Turtle_ShieldRush"),    // 철벽 충격 → 토드 방패 돌진
        ("Turtle_4", "Turtle_Flag"),          // 절대 방어 → 토드 깃발
        ("YeonJihwa_1", "YeonJihwa_Flower"),  // 생명 회복 → 연지화 스킬 꽃
        ("YeonJihwa_2", "YeonJihwa_Flower"),  // 붉은 꽃 → 연지화 스킬 꽃
        ("YeonJihwa_3", "YeonJihwa_Bloom"),   // 피어나는 꽃 → 연지화 꽃[만개]
        ("YeonJihwa_4", "YeonJihwa_FormChange"), // 생명의 파동 → 연지화 폼체인지
    };

    [MenuItem("Tools/Main Menu/Install Battle Sounds")]
    public static void Install()
    {
        int linked = 0;
        foreach (var (skillName, soundName) in Map)
        {
            var clip = LoadSound(soundName);
            var skill = AssetDatabase.LoadAssetAtPath<BattleSystem.SkillData>(Skills + skillName + ".asset");
            if (clip == null || skill == null) { Debug.LogWarning($"효과음 연결 실패: {skillName} ← {soundName}"); continue; }
            skill.sound = clip; skill.soundVolume = .8f;
            EditorUtility.SetDirty(skill);
            linked++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"BATTLE_SOUNDS_INSTALLED {linked}/{Map.Length}");
        InstallKkwariSounds();
        InstallDragonSounds();
    }

    [MenuItem("Tools/Main Menu/Install Kkwari Sounds")]
    public static void InstallKkwariSounds()
    {
        var gaze = LoadSound("Kkwari_Gaze");
        var swing = LoadSound("Kkwari_Swing");
        if (gaze == null || swing == null) throw new System.Exception("꽈리 효과음 파일이 없습니다.");

        foreach (string skillName in new[] { "Kkwari_1", "Kkwari_2", "Kkwari_3", "Kkwari_4", "GiantKkwari_1" })
        {
            var skill = AssetDatabase.LoadAssetAtPath<BattleSystem.SkillData>(Skills + skillName + ".asset");
            if (skill == null) throw new System.Exception("꽈리 스킬 데이터가 없습니다: " + skillName);
            skill.sound = gaze;
            skill.effectStartSound = swing;
            skill.soundVolume = .8f;
            EditorUtility.SetDirty(skill);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("KKWARI_SOUNDS_INSTALLED");
    }

    [MenuItem("Tools/Main Menu/Install Dragon Sounds")]
    public static void InstallDragonSounds()
    {
        foreach (var (skillName, soundName) in new[] { ("Dragon_2", "Dragon_Roar"), ("Dragon_3", "Dragon_ReverseScale"), ("Dragon_PlumArrow", "Dragon_PlumArrow") })
        {
            var clip = LoadSound(soundName);
            var skill = AssetDatabase.LoadAssetAtPath<BattleSystem.SkillData>(Skills + skillName + ".asset");
            if (clip == null || skill == null) throw new System.Exception("용 효과음 연결 실패: " + skillName);
            skill.sound = clip;
            EditorUtility.SetDirty(skill);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("DRAGON_SOUNDS_INSTALLED");
    }

    private static AudioClip LoadSound(string soundName)
    {
        var path = Folder + soundName + ".wav";
        if (AssetImporter.GetAtPath(path) is AudioImporter importer)
        {
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .7f;
            importer.defaultSampleSettings = s; importer.forceToMono = true; importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
}
