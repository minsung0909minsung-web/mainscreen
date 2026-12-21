using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BattleSystem.EditorTools
{
    // 지급받은 원본 프레임을 Inspector에서 편집 가능한 데이터에 자동 연결합니다.
    internal static class BattleRealArt
    {
        private const string Root = "Assets/Battle/";
        private const string Art = Root + "Art/Animations/";
        private const string ResearchBackground = Root + "Art/Background/ResearchLab.png";

        internal static Sprite Background(Sprite current = null)
        {
            // 사용자가 직접 연결한 다른 배경은 덮어쓰지 않습니다.
            if (current != null && AssetDatabase.GetAssetPath(current) != Root + "Art/Background/LabArena.png")
                return current;
            return LoadSprite(ResearchBackground, false) ?? BattleFieldArt.Background();
        }

        internal static void Configure(BattleSettings settings)
        {
            if (settings == null) throw new InvalidOperationException("BattleSettings가 연결되어 있지 않습니다.");
            CharacterData clock = MakeCharacter("Clock", "티메르", "디버퍼", 110,
                new Vector2(0.457f, 0.7031f), 0.5156f, 0.87f,
                new[] {
                    MakeSkill("Clock", 1, "시간 타격", SkillTarget.SingleEnemy, 0.10f, 0.55f, "Effect1", 0.08f, Damage(22)),
                    MakeSkill("Clock", 2, "시간 왜곡", SkillTarget.SingleEnemy, 0.10f, 0.55f, "Effect2", 0.08f, Damage(38)),
                    MakeSkill("Clock", 3, "시간 파동", SkillTarget.AllEnemies, 0.10f, 0.55f, "Effect3", 0.08f, Damage(48)),
                    MakeSkill("Clock", 4, "시간의 끝", SkillTarget.AllEnemies, 0.10f, 0.60f, "Effect4", 0.08f, Damage(72))
                });
            CharacterData turtle = MakeCharacter("Turtle", "거북이", "방어형", 150,
                new Vector2(0.4805f, 0.8203f), 0.5938f, 0.91f,
                new[] {
                    MakeSkill("Turtle", 1, "강철의 타격", SkillTarget.SingleEnemy, 0.085f, 0.48f, null, 0f,
                        Damage(18), new EffectData(EffectType.Shield, 10, EffectTarget.Caster, 1)),
                    MakeSkill("Turtle", 2, "등껍질 방어", SkillTarget.SingleAlly, 0.085f, 0.55f, null, 0f,
                        new EffectData(EffectType.Shield, 30, EffectTarget.SkillTargets, 1)),
                    MakeSkill("Turtle", 3, "철벽 충격", SkillTarget.AllEnemies, 0.085f, 0.55f, null, 0f,
                        Damage(28), new EffectData(EffectType.Shield, 18, EffectTarget.AllAllies, 1)),
                    MakeSkill("Turtle", 4, "절대 방어", SkillTarget.AllAllies, 0.075f, 0.65f, null, 0f,
                        new EffectData(EffectType.Shield, 50, EffectTarget.SkillTargets, 1))
                });
            CharacterData yeon = MakeCharacter("YeonJihwa", "연지화", "지원형", 80,
                new Vector2(0.44f, 0.81f), 0.59f, 0.87f,
                new[] {
                    MakeSkill("YeonJihwa", 1, "생명 회복", SkillTarget.SingleAlly, 0.10f, 0.55f, "Effect1", 0.10f,
                        new EffectData(EffectType.Heal, 18, EffectTarget.SkillTargets, 1)),
                    MakeSkill("YeonJihwa", 2, "붉은 꽃", SkillTarget.SingleEnemy, 0.10f, 0.55f, "Effect2", 0.09f,
                        Damage(34), new EffectData(EffectType.AttackDown, 15, EffectTarget.SkillTargets, 2)),
                    MakeSkill("YeonJihwa", 3, "피어나는 꽃", SkillTarget.AllEnemies, 0.10f, 0.55f, "Effect3", 0.09f,
                        Damage(38), new EffectData(EffectType.AttackDown, 20, EffectTarget.SkillTargets, 2)),
                    MakeSkill("YeonJihwa", 4, "생명의 파동", SkillTarget.AllAllies, 0.10f, 0.68f, null, 0f,
                        new EffectData(EffectType.Heal, 50, EffectTarget.SkillTargets, 1))
                });
            SkillData cha3 = MakeSkill("ChaIseol", 3, "비검", SkillTarget.SingleEnemy, 0.09f, 0.45f, null, 0f, Damage(55));
            // 이 스킬에는 따로 받은 칼 그림을 투사체로 사용합니다.
            if (cha3.projectileSprite == null)
            {
                cha3.projectileSprite = LoadSprite(Art + "ChaIseol/Sword.png");
                EditorUtility.SetDirty(cha3);
            }
            CharacterData cha = MakeCharacter("ChaIseol", "차이설", "공격형", 115,
                new Vector2(0.4688f, 0.7109f), 0.4922f, 0.86f,
                new[] {
                    MakeSkill("ChaIseol", 1, "베기", SkillTarget.SingleEnemy, 0.085f, 0.52f, null, 0f, Damage(24)),
                    MakeSkill("ChaIseol", 2, "무기 강화", SkillTarget.SingleEnemy, 0.085f, 0.78f, null, 0f,
                        Damage(40), new EffectData(EffectType.AttackUp, 15, EffectTarget.Caster, 2)),
                    cha3,
                    MakeSkill("ChaIseol", 4, "달빛 참격", SkillTarget.AllEnemies, 0.075f, 0.60f, null, 0f, Damage(70))
                });
            SkillData k1 = MakeSkill("Kkwari", 1, "가시 공격", SkillTarget.SingleEnemy, 0.10f, 0.68f, "Effect2", 0.09f, Damage(15));
            if (k1.castEffect == null || !k1.castEffect.HasFrames)
            {
                k1.castEffect = LoadMotion("Kkwari/Effect1", 0.10f);
                EditorUtility.SetDirty(k1);
            }
            CharacterData kkwari = MakeCharacter("Kkwari", "꽈리", "연구소 적", 95,
                new Vector2(0.4141f, 0.7656f), 0.6719f, 0.86f,
                new[] {
                    k1,
                    MakeSkill("Kkwari", 2, "강화 가시", SkillTarget.SingleEnemy, 0.1f, 0.55f, null, 0f, Damage(20)),
                    MakeSkill("Kkwari", 3, "확산 가시", SkillTarget.AllEnemies, 0.1f, 0.55f, null, 0f, Damage(16)),
                    MakeSkill("Kkwari", 4, "가시 폭발", SkillTarget.AllEnemies, 0.1f, 0.55f, null, 0f, Damage(28))
                });

            // 일반 쥐 원본과 승인된 자주색 팔레트를 이용해 강화 개체를 생성합니다.
            MutantRatArt.EnsureEnhancedFrames();
            CharacterData rat = MakeRat("MutantRat", "돌연변이 쥐", 80, 18, 20, 0.60f, 145f);
            CharacterData eliteRat = MakeRat("EnhancedRat", "강화 돌연변이 쥐", 135, 26, 35, 0.72f, 158f);

            // 기존 사용자의 후보 배열은 유지하고 층별 자동 등장 데이터만 연결합니다.
            if (settings.mutantRat == null) settings.mutantRat = rat;
            if (settings.enhancedMutantRat == null) settings.enhancedMutantRat = eliteRat;
            if (settings.kkwari == null) settings.kkwari = kkwari;

            if (settings.availableParty == null || settings.availableParty.Length == 0)
                settings.availableParty = new[] { clock, turtle, yeon, cha };
            if (settings.defaultParty == null || settings.defaultParty.Length != BattleSettings.PartySize
                || Array.Exists(settings.defaultParty, member => member == null)
                || IsOldSampleParty(settings.defaultParty))
                settings.defaultParty = new[] { clock, turtle, yeon };
            if (settings.enemyPool == null || settings.enemyPool.Length == 0 || IsOldEnemyPool(settings.enemyPool))
                settings.enemyPool = new[] { kkwari };
            // 기존 프로젝트에도 새 기획을 한 번만 적용합니다. 이후 Inspector에서 수정한 값은 보존합니다.
            if (settings.contentRevision < 1)
            {
                ApplyRoleRevision(clock, turtle, yeon, cha);
                settings.contentRevision = 1;
            }
            if (settings.contentRevision < 2)
            {
                clock.displayName = "티메르";
                EditorUtility.SetDirty(clock);
                SkillData portalSkill = cha.ultimateSkill;
                if (portalSkill != null)
                {
                    // 31장 원본 시퀀스: 14번과 28번은 투명 프레임, 24번은 가장 큰 참격.
                    portalSkill.moveToTarget = false;
                    // 완전히 투명한 PNG도 타임라인에서 자리를 유지하도록 복구합니다.
                    if (portalSkill.bodyMotion == null || portalSkill.bodyMotion.frames == null ||
                        portalSkill.bodyMotion.frames.Length != 31)
                        RestorePortalFrameOrder(portalSkill);
                    portalSkill.teleportOnFrames = true;
                    portalSkill.teleportDepartureFrame = 14;
                    portalSkill.teleportImpactFrame = 24;
                    portalSkill.teleportReturnFrame = 28;
                    EditorUtility.SetDirty(portalSkill);
                }
                settings.contentRevision = 2;
            }
            if (settings.contentRevision < 3)
            {
                settings.ultimateGainPerDamage = 0.5f;
                if (clock.skill3 != null)
                {
                    clock.skill3.displayName = "시간 강탈";
                    var effects = new List<EffectData>();
                    if (clock.skill3.effects != null)
                        foreach (var effect in clock.skill3.effects)
                            if (effect != null && effect.type != EffectType.Stun &&
                                effect.type != EffectType.LifeSteal) effects.Add(effect);
                    effects.Add(new EffectData(EffectType.LifeSteal, 25, EffectTarget.Caster, 1));
                    clock.skill3.effects = effects;
                    EditorUtility.SetDirty(clock.skill3);
                }
                settings.contentRevision = 3;
            }
            if (settings.contentRevision < 4)
            {
                // 직접 무기/주먹/방패를 휘두르는 모션만 근접 이동을 사용합니다.
                ConfigureMelee(cha.skill1, 142f);
                ConfigureMelee(cha.skill2, 142f);
                ConfigureMelee(turtle.skill1, 110f);
                ConfigureMelee(turtle.skill3, 125f);
                settings.contentRevision = 4;
            }
            if (settings.contentRevision < 5)
            {
                // 원본 16장 중 주먹을 완전히 뻗는 13번, 방패를 내지르는 11번에 피해를 적용합니다.
                ConfigureExactImpact(turtle.skill1, 13, 0.05f);
                ConfigureExactImpact(turtle.skill3, 11, 0f);
                settings.contentRevision = 5;
            }
            if (settings.contentRevision < 6)
            {
                // 실제 원본 PNG의 타격/발사/효과 완성 프레임으로 보정합니다.
                // 한 번만 적용하고 이후 인스펙터에서 수정하는 값은 유지합니다.
                ConfigureExactImpact(cha.skill1, 10, 0f);
                ConfigureExactImpact(cha.skill2, 25, 0f);
                if (cha.skill3 != null && cha.skill3.bodyMotion != null &&
                    cha.skill3.bodyMotion.HasFrames && cha.skill3.bodyMotion.frames.Length >= 16)
                {
                    cha.skill3.projectileLaunchFrame = 16;
                    EditorUtility.SetDirty(cha.skill3);
                }
                // 차이설 궁극기 14/24/28과 토드 1/3의 기존 정확한 타격 프레임은 유지합니다.
                ConfigureExactImpact(turtle.skill2, 10, 0f);
                ConfigureExactImpact(turtle.ultimateSkill, 25, 0f);

                // 티메르: 대상 이펙트가 만들어지는 과정 후 실제 타격 때 효과를 적용합니다.
                ConfigureEffectImpact(clock.skill1, 3, 11);
                ConfigureEffectImpact(clock.skill2, 3, 6);
                ConfigureEffectImpact(clock.skill3, 3, 5);
                ConfigureEffectImpact(clock.ultimateSkill, 5, 9);
                // 연지화: 빛이 모이고 꽃이 피는 타이밍에 회복/강화가 적용됩니다.
                ConfigureEffectImpact(yeon.skill1, 3, 2);
                ConfigureEffectImpact(yeon.skill2, 5, 7);
                ConfigureEffectImpact(yeon.skill3, 4, 9);
                ConfigureExactImpact(yeon.ultimateSkill, 4, 0f);

                // 꽈리: 6번 휘두르는 그림과 피격 위치의 첫 노란 공격 이펙트에 맞춥니다.
                ConfigureEffectImpact(kkwari.skill1, 6, 2);
                // 별도 그림이 아직 연결되지 않은 변형 공격도 같은 원본을 사용합니다.
                ConfigureEnemyVariant(kkwari.skill2, kkwari.skill1);
                ConfigureEnemyVariant(kkwari.skill3, kkwari.skill1);
                ConfigureEnemyVariant(kkwari.ultimateSkill, kkwari.skill1);
                settings.contentRevision = 6;
            }
            if (settings.contentRevision < 7)
            {
                // 예전 맵 코드가 참고하는 후보 목록도 보존하며 새 몬스터를 추가합니다.
                var pool = new List<CharacterData>(settings.enemyPool ?? Array.Empty<CharacterData>());
                if (!pool.Contains(rat)) pool.Add(rat);
                if (!pool.Contains(eliteRat)) pool.Add(eliteRat);
                settings.enemyPool = pool.ToArray();
                settings.contentRevision = 7;
            }
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static CharacterData MakeRat(string id, string displayName, int hp, int damage,
            int heal, float scale, float stopDistance)
        {
            string characterPath = Root + "Data/Characters/" + id + ".asset";
            string bitePath = Root + "Data/Skills/" + id + "_1.asset";
            string healPath = Root + "Data/Skills/" + id + "_2.asset";
            bool newCharacter = AssetDatabase.LoadAssetAtPath<CharacterData>(characterPath) == null;
            bool newBite = AssetDatabase.LoadAssetAtPath<SkillData>(bitePath) == null;
            bool newHeal = AssetDatabase.LoadAssetAtPath<SkillData>(healPath) == null;

            SkillData bite = MakeSkill(id, 1, "물어뜯기", SkillTarget.SingleEnemy,
                0.08f, 0.6f, null, 0f, Damage(damage));
            if (newBite || bite.exactImpactFrame == 0 && bite.BodyDuration > 0f && newCharacter)
            {
                ConfigureMelee(bite, stopDistance);
                ConfigureExactImpact(bite, 7, 0f);
            }
            SkillData recovery = MakeSkill(id, 2, "변이 회복", SkillTarget.Self,
                0.10f, 0.6f, null, 0f, new EffectData(EffectType.Heal, heal, EffectTarget.SkillTargets, 1));
            if (newHeal) ConfigureExactImpact(recovery, 4, 0f);

            // 적은 기본 공격과 회복만 사용합니다. 나머지 두 스킬은 비워 둡니다.
            var data = MakeCharacter(id, displayName, "연구소 적", hp,
                new Vector2(0.55f, 0.828125f), 0.53125f, scale,
                new SkillData[] { bite, recovery, null, null });
            if (newCharacter)
            {
                data.enemyHealSkill = recovery;
                data.enemyHealHealthFraction = 0.4f;
                data.enemyHealMaxUses = 1;
                EditorUtility.SetDirty(data);
            }
            return data;
        }

        private static void ConfigureExactImpact(SkillData skill, int frame, float secondsPerFrame)
        {
            if (skill == null || skill.bodyMotion == null || !skill.bodyMotion.HasFrames ||
                skill.bodyMotion.frames.Length < frame) return;
            skill.exactImpactFrame = frame;
            if (secondsPerFrame > 0f) skill.bodyMotion.secondsPerFrame = secondsPerFrame;
            EditorUtility.SetDirty(skill);
        }

        private static void ConfigureEffectImpact(SkillData skill, int startFrame, int hitFrame)
        {
            if (skill == null || skill.impactEffect == null || !skill.impactEffect.HasFrames ||
                skill.impactEffect.frames.Length < hitFrame) return;
            SpriteMotion reference = skill.BodyDuration > 0f ? skill.bodyMotion : skill.castEffect;
            skill.effectStartFrame = reference != null && reference.HasFrames &&
                reference.frames.Length >= startFrame ? startFrame : 0;
            skill.impactEffectHitFrame = hitFrame;
            EditorUtility.SetDirty(skill);
        }

        private static void ConfigureEnemyVariant(SkillData skill, SkillData original)
        {
            if (skill == null || original == null) return;
            // 자체 애니메이션이 있으면 건드리지 않습니다.
            if (skill.WindupDuration > 0f || skill.ImpactDuration > 0f || skill.projectileSprite != null) return;
            if (original.castEffect != null && original.castEffect.HasFrames)
                skill.castEffect = new SpriteMotion
                {
                    frames = (Sprite[])original.castEffect.frames.Clone(),
                    secondsPerFrame = original.castEffect.Step
                };
            if (original.impactEffect != null && original.impactEffect.HasFrames)
                skill.impactEffect = new SpriteMotion
                {
                    frames = (Sprite[])original.impactEffect.frames.Clone(),
                    secondsPerFrame = original.impactEffect.Step
                };
            ConfigureEffectImpact(skill, 6, 2);
            EditorUtility.SetDirty(skill);
        }

        private static void ConfigureMelee(SkillData skill, float distance)
        {
            if (skill == null || skill.HasPortalTimeline) return;
            skill.moveToTarget = true;
            skill.moveSeconds = 0.28f;
            skill.stopDistance = distance;
            EditorUtility.SetDirty(skill);
        }

        private static void RestorePortalFrameOrder(SkillData skill)
        {
            var sequence = new SpriteMotion
            {
                secondsPerFrame = skill.bodyMotion != null ? skill.bodyMotion.Step : 0.075f,
                frames = new Sprite[31]
            };
            for (int i = 0; i < sequence.frames.Length; i++)
            {
                string path = Art + "ChaIseol/Ultimate/frame_" + (i + 1).ToString("D3") + ".png";
                sequence.frames[i] = LoadSprite(path);
                if (sequence.frames[i] == null && i != 13 && i != 27)
                {
                    Debug.LogWarning("[Battle] 차이설 궁극기 원본 프레임이 없음: " + path);
                    return;
                }
            }
            skill.bodyMotion = sequence;
        }

        private static void ApplyRoleRevision(CharacterData clock, CharacterData turtle,
            CharacterData yeon, CharacterData cha)
        {
            clock.role = "디버퍼";
            turtle.displayName = "토드";
            yeon.role = "회복 / 버프";
            EditorUtility.SetDirty(clock);
            EditorUtility.SetDirty(turtle);
            EditorUtility.SetDirty(yeon);

            // 시계의 기존 시연 공격량은 유지하면서 디버프를 추가합니다.
            AddDebuff(clock.skill2, SkillTarget.SingleEnemy, EffectType.AttackDown, 20, 2);
            AddDebuff(clock.skill3, SkillTarget.SingleEnemy, EffectType.Stun, 1, 1);
            AddDebuff(clock.ultimateSkill, SkillTarget.AllEnemies, EffectType.Stun, 1, 1);

            // 연지화는 아군에게만 회복과 공격력 증가를 제공합니다.
            SetEffects(yeon.skill2, SkillTarget.SingleAlly,
                new EffectData(EffectType.AttackUp, 10, EffectTarget.SkillTargets, 2));
            SetEffects(yeon.skill3, SkillTarget.AllAllies,
                new EffectData(EffectType.AttackUp, 10, EffectTarget.SkillTargets, 2));
            int heal = 50;
            if (yeon.ultimateSkill.effects != null)
                foreach (EffectData e in yeon.ultimateSkill.effects)
                    if (e != null && e.type == EffectType.Heal) { heal = e.amount; break; }
            SetEffects(yeon.ultimateSkill, SkillTarget.AllAllies,
                new EffectData(EffectType.Heal, heal, EffectTarget.SkillTargets, 1),
                new EffectData(EffectType.AttackUp, 15, EffectTarget.SkillTargets, 2));

            // 차이설은 첫 번째 실제 공격 대상에게 이동하고, 궁극기를 재생한 뒤 돌아옵니다.
            cha.ultimateSkill.moveToTarget = true;
            cha.ultimateSkill.moveSeconds = 0.32f;
            cha.ultimateSkill.stopDistance = 145f;
            EditorUtility.SetDirty(cha.ultimateSkill);
        }

        private static void AddDebuff(SkillData skill, SkillTarget target, EffectType type, int amount, int turns)
        {
            if (skill == null) return;
            var effects = new List<EffectData>();
            if (skill.effects != null)
                foreach (EffectData e in skill.effects)
                    if (e != null && e.type != type)
                        effects.Add(e);
            effects.Add(new EffectData(type, amount, EffectTarget.SkillTargets, turns));
            skill.target = target;
            skill.effects = effects;
            EditorUtility.SetDirty(skill);
        }

        private static void SetEffects(SkillData skill, SkillTarget target, params EffectData[] effects)
        {
            if (skill == null) return;
            skill.target = target;
            skill.effects = new List<EffectData>(effects);
            EditorUtility.SetDirty(skill);
        }

        private static bool IsOldSampleParty(CharacterData[] party)
        {
            if (party.Length != 3) return false;
            var originals = new HashSet<string> { "Zero", "Guard", "Lumi" };
            foreach (CharacterData c in party)
                if (c == null || !originals.Remove(Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(c)))) return false;
            return true;
        }

        private static bool IsOldEnemyPool(CharacterData[] pool)
        {
            foreach (CharacterData c in pool)
            {
                if (c == null) continue;
                string id = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(c));
                if (id != "Drone" && id != "Mutant" && id != "Sentinel") return false;
            }
            return true;
        }

        private static EffectData Damage(int amount)
        {
            return new EffectData(EffectType.Damage, amount, EffectTarget.SkillTargets, 1);
        }

        private static SkillData MakeSkill(string id, int rank, string title, SkillTarget target,
            float step, float impact, string effectFolder, float effectStep, params EffectData[] effects)
        {
            string suffix = rank == 4 ? "Ultimate" : "Skill" + rank;
            string path = Root + "Data/Skills/" + id + "_" + rank + ".asset";
            SkillData skill = AssetDatabase.LoadAssetAtPath<SkillData>(path);
            bool created = skill == null;
            if (created)
            {
                skill = ScriptableObject.CreateInstance<SkillData>();
                skill.displayName = title;
                skill.target = target;
                skill.effects = new List<EffectData>(effects);
                skill.impactFraction = impact;
                skill.effectSize = id == "Kkwari" ? 390f : 370f;
                AssetDatabase.CreateAsset(skill, path);
            }
            if (skill.bodyMotion == null || !skill.bodyMotion.HasFrames)
                skill.bodyMotion = LoadMotion(id + "/" + suffix, step);
            if (effectFolder != null && (skill.impactEffect == null || !skill.impactEffect.HasFrames))
                skill.impactEffect = LoadMotion(id + "/" + effectFolder, effectStep);
            if (skill.cardSprite == null)
            {
                // 카드 원화가 제공되기 전에는 대기 스프라이트를 임시로 사용합니다.
                SpriteMotion idle = LoadMotion(id + "/Idle", 0.15f);
                skill.cardSprite = idle.At(0f, false);
            }
            EditorUtility.SetDirty(skill);
            return skill;
        }

        private static CharacterData MakeCharacter(string id, string name, string role, int hp,
            Vector2 anchor, float fraction, float scale, SkillData[] skills)
        {
            string path = Root + "Data/Characters/" + id + ".asset";
            CharacterData data = AssetDatabase.LoadAssetAtPath<CharacterData>(path);
            bool created = data == null;
            if (created)
            {
                data = ScriptableObject.CreateInstance<CharacterData>();
                data.displayName = name;
                data.role = role;
                data.maxHealth = hp;
                data.poseAnchor = anchor;
                data.idleHeightFraction = fraction;
                data.displayBodyScale = scale;
                AssetDatabase.CreateAsset(data, path);
            }
            if (data.idleMotion == null || !data.idleMotion.HasFrames)
                data.idleMotion = LoadMotion(id + "/Idle", 0.15f);
            if (data.hitMotion == null || !data.hitMotion.HasFrames)
                data.hitMotion = LoadMotion(id + "/Hit", 0.10f);
            if (data.battleSprite == null) data.battleSprite = data.idleMotion.At(0f, false);
            if (data.portraitSprite == null) data.portraitSprite = data.battleSprite;
            if (data.skill1 == null) data.skill1 = skills[0];
            if (data.skill2 == null) data.skill2 = skills[1];
            if (data.skill3 == null) data.skill3 = skills[2];
            if (data.ultimateSkill == null) data.ultimateSkill = skills[3];
            EditorUtility.SetDirty(data);
            return data;
        }

        private static SpriteMotion LoadMotion(string relativeFolder, float step)
        {
            var motion = new SpriteMotion { secondsPerFrame = Mathf.Max(0.02f, step) };
            string folder = Art + relativeFolder;
            if (!Directory.Exists(folder)) return motion;
            string[] paths = Directory.GetFiles(folder, "*.png");
            Array.Sort(paths, StringComparer.Ordinal);
            var frames = new List<Sprite>();
            foreach (string path in paths)
            {
                Sprite sprite = LoadSprite(path.Replace('\\', '/'));
                if (sprite != null) frames.Add(sprite);
            }
            motion.frames = frames.ToArray();
            return motion;
        }

        private static Sprite LoadSprite(string path, bool pixel = true)
        {
            if (!File.Exists(path)) return null;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }
            if (importer == null) return null;
            FilterMode filter = pixel ? FilterMode.Point : FilterMode.Bilinear;
            if (importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single || importer.filterMode != filter
                || importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed
                || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.filterMode = filter;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }

    // 향후 Art/Animations에 추가할 PNG도 픽셀 모양을 유지합니다.
    internal sealed class BattleFrameImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Battle/Art/Animations/", StringComparison.Ordinal)) return;
            var tex = (TextureImporter)assetImporter;
            tex.textureType = TextureImporterType.Sprite;
            tex.spriteImportMode = SpriteImportMode.Single;
            tex.alphaIsTransparency = true;
            tex.mipmapEnabled = false;
            tex.textureCompression = TextureImporterCompression.Uncompressed;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Point;
        }
    }
}
