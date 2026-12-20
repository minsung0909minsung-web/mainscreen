using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BattleSystem.EditorTools
{
    internal static class BattleSampleData
    {
        private const string DataPath = "Assets/Battle/Data/";

        internal static BattleSettings CreateOrRepair(Font artFont)
        {
            Color32 attack = new Color32(182, 70, 80, 255);
            Color32 defense = new Color32(60, 128, 187, 255);
            Color32 support = new Color32(60, 161, 113, 255);
            Color32 drone = new Color32(190, 137, 57, 255);
            Color32 mutant = new Color32(152, 79, 180, 255);
            Color32 sentinel = new Color32(118, 135, 155, 255);

            SkillData[] zeroSkills =
            {
                Skill("Zero_1", "강타", SkillTarget.SingleEnemy, attack, artFont,
                    Fx(EffectType.Damage, 22)),
                Skill("Zero_2", "강화 강타", SkillTarget.SingleEnemy, attack, artFont,
                    Fx(EffectType.Damage, 38), Fx(EffectType.DamageOverTime, 8, turns:2)),
                Skill("Zero_3", "연쇄 폭발", SkillTarget.AllEnemies, attack, artFont,
                    Fx(EffectType.Damage, 55)),
                Skill("Zero_Ult", "한계 돌파", SkillTarget.AllEnemies, attack, artFont,
                    Fx(EffectType.Damage, 75), Fx(EffectType.DamageOverTime, 12, turns:2))
            };

            SkillData[] guardSkills =
            {
                Skill("Guard_1", "보호막", SkillTarget.SingleAlly, defense, artFont,
                    Fx(EffectType.Shield, 25), Fx(EffectType.Damage, 5, EffectTarget.AllEnemies)),
                Skill("Guard_2", "집단 방어", SkillTarget.AllAllies, defense, artFont,
                    Fx(EffectType.Shield, 18), Fx(EffectType.Damage, 8, EffectTarget.AllEnemies)),
                Skill("Guard_3", "철벽 방어", SkillTarget.AllAllies, defense, artFont,
                    Fx(EffectType.Shield, 35), Fx(EffectType.AttackDown, 25,
                        EffectTarget.AllEnemies, 2), Fx(EffectType.Damage, 12, EffectTarget.AllEnemies)),
                Skill("Guard_Ult", "절대 방벽", SkillTarget.AllAllies, defense, artFont,
                    Fx(EffectType.Shield, 50), Fx(EffectType.Heal, 20),
                    Fx(EffectType.Damage, 18, EffectTarget.AllEnemies))
            };

            SkillData[] lumiSkills =
            {
                Skill("Lumi_1", "응급 치료", SkillTarget.SingleAlly, support, artFont,
                    Fx(EffectType.Heal, 24), Fx(EffectType.Damage, 4, EffectTarget.AllEnemies)),
                Skill("Lumi_2", "강화 치료", SkillTarget.SingleAlly, support, artFont,
                    Fx(EffectType.Heal, 36), Fx(EffectType.AttackUp, 25, turns:2),
                    Fx(EffectType.Damage, 6, EffectTarget.AllEnemies)),
                Skill("Lumi_3", "집단 치료", SkillTarget.AllAllies, support, artFont,
                    Fx(EffectType.Heal, 30), Fx(EffectType.AttackUp, 20, turns:2),
                    Fx(EffectType.Damage, 10, EffectTarget.AllEnemies)),
                Skill("Lumi_Ult", "생명의 파동", SkillTarget.AllAllies, support, artFont,
                    Fx(EffectType.Heal, 60), Fx(EffectType.AttackUp, 30, turns:2),
                    Fx(EffectType.Damage, 16, EffectTarget.AllEnemies))
            };

            CharacterData zero = Character("Zero", "제로", "공격형", 110, attack, zeroSkills, artFont);
            CharacterData guard = Character("Guard", "가드", "방어형", 150, defense, guardSkills, artFont);
            CharacterData lumi = Character("Lumi", "루미", "지원형", 95, support, lumiSkills, artFont);

            CharacterData d = Character("Drone", "경비 드론", "경비 기체", 65, drone,
                EnemySkills("Drone", "충격탄", 12, drone, artFont), artFont);

            CharacterData m = Character("Mutant", "변이 실험체", "실험 구역", 85, mutant,
                EnemySkills("Mutant", "할퀴기", 16, mutant, artFont), artFont);

            CharacterData s = Character("Sentinel", "연구소 센티널", "방어 기체", 105, sentinel,
                EnemySkills("Sentinel", "중장 공격", 20, sentinel, artFont), artFont);

            string settingsPath = DataPath + "BattleSettings.asset";
            BattleSettings settings = GetOrCreate<BattleSettings>(settingsPath, out bool created);

            if (created || settings.defaultParty == null || settings.defaultParty.Length != 3)
                settings.defaultParty = new[] { zero, guard, lumi };
            else
            {
                var defaults = new[] { zero, guard, lumi };
                for (int i = 0; i < 3; i++)
                    if (settings.defaultParty[i] == null)
                        settings.defaultParty[i] = defaults[i];
            }

            if (settings.enemyPool == null || settings.enemyPool.Length == 0)
                settings.enemyPool = new[] { d, m, s };

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }

        private static EffectData Fx(EffectType kind, int amount,
            EffectTarget target = EffectTarget.SkillTargets, int turns = 1)
        {
            return new EffectData(kind, amount, target, turns);
        }

        private static SkillData[] EnemySkills(string id, string attackName,
            int damage, Color32 color, Font font)
        {
            // 시연 적 AI는 첫 번째 스킬만 사용합니다.
            // 나머지도 필요할 때 인스펙터에서 활용할 수 있도록 준비합니다.
            return new[]
            {
                Skill(id + "_1", attackName, SkillTarget.SingleEnemy, color, font,
                    Fx(EffectType.Damage, damage)),
                Skill(id + "_2", "강화 " + attackName, SkillTarget.SingleEnemy, color, font,
                    Fx(EffectType.Damage, damage + 8)),
                Skill(id + "_3", "확산 공격", SkillTarget.AllEnemies, color, font,
                    Fx(EffectType.Damage, damage + 4)),
                Skill(id + "_Ult", "최대 출력", SkillTarget.AllEnemies, color, font,
                    Fx(EffectType.Damage, damage + 15))
            };
        }

        private static SkillData Skill(string id, string displayName, SkillTarget target,
            Color32 color, Font font, params EffectData[] effects)
        {
            SkillData data = GetOrCreate<SkillData>(
                DataPath + "Skills/" + id + ".asset", out bool created);

            if (created)
            {
                data.displayName = displayName;
                data.target = target;
                data.effects = new List<EffectData>(effects);
            }

            if (data.cardSprite == null)
                data.cardSprite = BattlePlaceholderArt.Create(
                    "Card_" + id, data.displayName, color, true, font);

            EditorUtility.SetDirty(data);
            return data;
        }

        private static CharacterData Character(string id, string displayName, string role,
            int hp, Color32 color, SkillData[] skills, Font font)
        {
            CharacterData data = GetOrCreate<CharacterData>(
                DataPath + "Characters/" + id + ".asset", out bool created);

            if (created)
            {
                data.displayName = displayName;
                data.role = role;
                data.maxHealth = hp;
            }

            if (data.skill1 == null) data.skill1 = skills[0];
            if (data.skill2 == null) data.skill2 = skills[1];
            if (data.skill3 == null) data.skill3 = skills[2];
            if (data.ultimateSkill == null) data.ultimateSkill = skills[3];

            if (data.battleSprite == null)
                data.battleSprite = BattlePlaceholderArt.Create(
                    "Unit_" + id, data.displayName, color, false, font);

            if (data.portraitSprite == null)
                data.portraitSprite = data.battleSprite;

            EditorUtility.SetDirty(data);
            return data;
        }

        private static T GetOrCreate<T>(string path, out bool created)
            where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;

            if (!created)
                return asset;

            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException("다른 종류의 파일이 이미 있습니다: " + path);

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
