using System.IO;
using System.Collections.Generic;
using BattleSystem;
using UnityEditor;
using UnityEngine;

// 전투 수치 조정 + 층 보스(2층 거대 꽈리, 3층 용)를 만든다.
// Tools > Main Menu > Install Battle Bosses
public static class BattleBossInstaller
{
    const string Data = "Assets/Battle/Data/";
    const string DragonArt = "Assets/Battle/Art/Characters/Dragon/";

    [MenuItem("Tools/Main Menu/Install Battle Bosses")]
    public static void Install()
    {
        // ---- 대원 수치 ----
        var yeon = Load<BattleSystem.CharacterData>("Characters/YeonJihwa");
        Set(yeon, "maxHealth", 80);
        SetEffect(Load<SkillData>("Skills/YeonJihwa_1"), EffectType.Heal, 18); // 생명 회복

        var guard = Load<SkillData>("Skills/Turtle_2"); // 등껍질 방어: 보호막 30 + 자신 도발 1턴
        SetEffect(guard, EffectType.Shield, 30);
        if (!guard.effects.Exists(e => e.type == EffectType.Taunt))
            guard.effects.Add(new EffectData(EffectType.Taunt, 1, EffectTarget.Caster, 1));
        EditorUtility.SetDirty(guard);

        // ---- 2층 보스: 거대 꽈리 ----
        var kkwari = Load<BattleSystem.CharacterData>("Characters/Kkwari");
        SetEffect(kkwari.skill1, EffectType.Damage, 20); // 꽈리 기본 공격 15 → 20
        var bigSpike = CopySkill(kkwari.skill1, "Skills/GiantKkwari_1", "거대 가시", 26);
        var giant = CopyCharacter(kkwari, "Characters/GiantKkwari");
        giant.displayName = "거대 꽈리";
        giant.role = "2층 보스";
        giant.maxHealth = 320;
        giant.displayBodyScale = 1.75f; // 보통 꽈리(0.86)의 약 2배
        giant.hudLift = 120f;
        giant.isBoss = true;
        giant.skill1 = bigSpike;
        EditorUtility.SetDirty(giant);

        // ---- 3층 보스: 용 ----
        var dragon = ConfigureDragonStanding();
        ConfigureDragonSkills(dragon);

        var settings = AssetDatabase.LoadAssetAtPath<BattleSettings>(Data + "BattleSettings.asset");
        settings.floor2Boss = giant;
        settings.floor3Boss = dragon;
        EditorUtility.SetDirty(settings);
        InstallKkwariGaze();
        AssetDatabase.SaveAssets();
        Debug.Log($"BATTLE_BOSSES_INSTALLED yeonHp={yeon.maxHealth} heal=18 shield=30 taunt=1 giant={giant.maxHealth} dragon={dragon.maxHealth}");
    }

    // 꽈리의 시선: 꽈리 공격에 맞은 대원은 1턴 동안 공격력 20% 감소
    public const int GazeAttackDown = 20;
    [MenuItem("Tools/Main Menu/Install Kkwari Gaze")]
    public static void InstallKkwariGaze()
    {
        foreach (var name in new[] { "Kkwari_1", "Kkwari_2", "Kkwari_3", "Kkwari_4", "GiantKkwari_1" })
        {
            var skill = Load<SkillData>("Skills/" + name);
            if (skill == null) throw new System.Exception("꽈리 스킬이 없습니다: " + name);
            skill.effects.RemoveAll(e => e.type == EffectType.AttackDown);
            skill.effects.Add(new EffectData(EffectType.AttackDown, GazeAttackDown, EffectTarget.SkillTargets, 1));
            EditorUtility.SetDirty(skill);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("KKWARI_GAZE_INSTALLED");
    }

    [MenuItem("Tools/Main Menu/Install Dragon Standing")]
    public static void InstallDragonStanding()
    {
        var dragon = ConfigureDragonStanding();
        var settings = AssetDatabase.LoadAssetAtPath<BattleSettings>(Data + "BattleSettings.asset");
        settings.floor3Boss = dragon;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Debug.Log($"DRAGON_STANDING_INSTALLED frames={dragon.idleMotion.frames.Length}");
    }

    [MenuItem("Tools/Main Menu/Install Dragon Skills")]
    public static void InstallDragonSkills()
    {
        var dragon = ConfigureDragonStanding();
        ConfigureDragonSkills(dragon);
        var settings = AssetDatabase.LoadAssetAtPath<BattleSettings>(Data + "BattleSettings.asset");
        settings.floor3Boss = dragon;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Debug.Log("DRAGON_SKILLS_INSTALLED");
    }

    static T Load<T>(string path) where T : Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(Data + path + ".asset");
        if (a == null) throw new System.Exception("없음: " + path);
        return a;
    }

    static void Set(Object o, string field, int value)
    {
        var so = new SerializedObject(o);
        so.FindProperty(field).intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetEffect(SkillData skill, EffectType type, int amount)
    {
        var e = skill.effects.Find(x => x.type == type);
        if (e == null) throw new System.Exception(skill.name + "에 " + type + " 효과가 없습니다");
        e.amount = amount;
        EditorUtility.SetDirty(skill);
    }

    static SkillData CopySkill(SkillData source, string path, string name, int damage)
    {
        var full = Data + path + ".asset";
        var copy = AssetDatabase.LoadAssetAtPath<SkillData>(full);
        if (copy == null) { copy = Object.Instantiate(source); AssetDatabase.CreateAsset(copy, full); }
        else EditorUtility.CopySerialized(source, copy);
        copy.name = Path.GetFileNameWithoutExtension(full);
        copy.displayName = name;
        copy.effects = new System.Collections.Generic.List<EffectData> { new EffectData(EffectType.Damage, damage, EffectTarget.SkillTargets, 1) };
        EditorUtility.SetDirty(copy);
        return copy;
    }

    static BattleSystem.CharacterData CopyCharacter(BattleSystem.CharacterData source, string path)
    {
        var full = Data + path + ".asset";
        var copy = AssetDatabase.LoadAssetAtPath<BattleSystem.CharacterData>(full);
        if (copy == null) { copy = Object.Instantiate(source); AssetDatabase.CreateAsset(copy, full); }
        else EditorUtility.CopySerialized(source, copy);
        copy.name = Path.GetFileNameWithoutExtension(full);
        return copy;
    }

    // 제공된 원본 스탠딩 그림의 투명 여백과 발(꼬리 끝) 위치를 보존한다.
    static BattleSystem.CharacterData ConfigureDragonStanding()
    {
        SpriteMotion standing = LoadDragonMotion("Standing", .15f, 6);

        string assetPath = Data + "Characters/Dragon.asset";
        var dragon = AssetDatabase.LoadAssetAtPath<BattleSystem.CharacterData>(assetPath);
        if (dragon == null)
        {
            dragon = ScriptableObject.CreateInstance<BattleSystem.CharacterData>();
            dragon.displayName = "용";
            dragon.role = "3층 보스";
            dragon.maxHealth = 450;
            dragon.enemyActionsDisabled = true;
            AssetDatabase.CreateAsset(dragon, assetPath);
        }
        dragon.battleSprite = dragon.portraitSprite = standing.frames[0];
        dragon.idleMotion = standing;
        dragon.poseAnchor = new Vector2(.602f, .816f);
        dragon.idleHeightFraction = .668f;
        dragon.displayBodyScale = 2.2f;
        dragon.battlePositionOffset = new Vector2(260f, -60f); // 살짝 아래로(-35 → -60)
        dragon.isBoss = true;
        dragon.maxHealth = 1000; // 용 체력 450 → 1000
        dragon.hudLift = 350f;
        EditorUtility.SetDirty(dragon);
        return dragon;
    }

    static void ConfigureDragonSkills(BattleSystem.CharacterData dragon)
    {
        var charge = DragonSkill("Dragon_1", "몸통박치기", SkillTarget.SingleEnemy, new EffectData(EffectType.Damage, 28));
        charge.moveToTarget = true;
        charge.moveSeconds = .45f;
        charge.stopDistance = 260f;

        var roar = DragonSkill("Dragon_2", "용 로어", SkillTarget.AllEnemies, new EffectData(EffectType.Damage, 18));
        roar.bodyMotion = LoadDragonMotion("Roar", .1f, 14);
        roar.exactImpactFrame = 10;

        var scale = DragonSkill("Dragon_3", "역린", SkillTarget.Self);
        scale.description = "생성 이후 2턴간 받은 피해가 100 이상이면 매화 화살로 반격한다. 생성 쿨타임 4턴.";
        scale.bodyMotion = LoadDragonMotion("ReverseScale", .12f, 13);
        scale.exactImpactFrame = 10;
        scale.sound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Battle/Art/Audio/Skills/Dragon_ReverseScale.wav");

        var evolution = DragonSkill("Dragon_4", "진화", SkillTarget.Self, new EffectData(EffectType.AttackUp, 30, EffectTarget.Caster, int.MaxValue));
        evolution.description = "체력 50% 이하에서 한 번 발동한다.";
        evolution.bodyMotion = LoadDragonMotion("Evolution", .13f, 10);
        evolution.exactImpactFrame = 10;
        evolution.sound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Battle/Art/Audio/Skills/Dragon_Evolution.mp3");

        var arrow = DragonSkill("Dragon_PlumArrow", "매화 화살", SkillTarget.SingleEnemy,
            new EffectData(EffectType.Damage, 30), new EffectData(EffectType.AttackDown, 10, EffectTarget.SkillTargets, 2));
        arrow.projectileSprite = LoadDragonSprite(DragonArt + "PlumArrow.png");
        arrow.projectileFromAbove = true;
        arrow.projectileSize = 260f;
        arrow.projectileSeconds = .5f;
        arrow.sound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Battle/Art/Audio/Skills/Dragon_PlumArrow.wav");

        foreach (var skill in new[] { charge, roar, scale, evolution, arrow })
        {
            skill.cardSprite = dragon.battleSprite;
            EditorUtility.SetDirty(skill);
        }
        dragon.skill1 = charge;
        dragon.skill2 = roar;
        dragon.skill3 = scale;
        dragon.ultimateSkill = evolution;
        dragon.dragonPlumArrow = arrow;
        dragon.enemyActionsDisabled = false;
        EditorUtility.SetDirty(dragon);
    }

    static SkillData DragonSkill(string id, string title, SkillTarget target, params EffectData[] effects)
    {
        string path = Data + "Skills/" + id + ".asset";
        var fresh = ScriptableObject.CreateInstance<SkillData>();
        fresh.displayName = title;
        fresh.target = target;
        fresh.effects = new List<EffectData>(effects);
        var existing = AssetDatabase.LoadAssetAtPath<SkillData>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(fresh, path);
            return fresh;
        }
        EditorUtility.CopySerialized(fresh, existing);
        Object.DestroyImmediate(fresh);
        existing.name = id;
        return existing;
    }

    static SpriteMotion LoadDragonMotion(string folder, float step, int count)
    {
        string[] paths = Directory.GetFiles(DragonArt + folder, "*.png");
        System.Array.Sort(paths, System.StringComparer.Ordinal);
        if (paths.Length != count) throw new System.Exception($"용 {folder} 프레임 수가 다릅니다.");
        var frames = new Sprite[paths.Length];
        for (int i = 0; i < paths.Length; i++) frames[i] = LoadDragonSprite(paths[i].Replace('\\', '/'));
        return new SpriteMotion { frames = frames, secondsPerFrame = step };
    }

    static Sprite LoadDragonSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
        if (importer.textureType != TextureImporterType.Sprite || importer.filterMode != FilterMode.Point)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spritePixelsPerUnit = 32;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.SaveAndReimport();
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) throw new System.Exception("용 스프라이트가 없습니다: " + path);
        return sprite;
    }
}
