using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BattleSystem
{
    // 캐릭터가 실제 전투 공간에 서 있는 형태입니다.
    // 투명한 클릭 영역, 발밑 그림자, 머리 위 체력바로 구성합니다.
    public sealed class CharacterView : MonoBehaviour, IPointerClickHandler
    {
        public const float Width = 260f;
        public const float Height = 370f;

        [SerializeField] private Image spriteImage;
        [SerializeField] private Shader whiteFlashShader;
        private Material whiteFlashMaterial;
        private Material regularMaterial;
        private bool flashing;
        [SerializeField] private Outline targetOutline;
        [SerializeField] private Image shadow;
        [SerializeField] private Image targetMark;
        [SerializeField] private Text attackPointer;
        private CanvasGroup attackGroup;
        private bool interactionActive;
        private bool interactionParticipant;
        private bool primaryAttackTarget;
        private bool selectableTarget;
        [SerializeField] private Text nameLabel;
        [SerializeField] private Text stateLabel;
        [SerializeField] private StatusIconView[] statusIcons;
        [SerializeField] private HealthBar health;
        [SerializeField] private RectTransform motionRoot;

        private BattleUI ui;
        private Coroutine motion;
        private Vector2 motionHome;
        public CharacterUnit Unit { get; private set; }
        private SpriteMotion activeMotion;
        private bool playOnce;
        private bool controlledPortalPose;
        private bool controlledExactPose;
        private float frameTime;
        private float hitFlash;
        private Coroutine travel;
        private Vector2 travelHome;
        private bool isAway;
        private bool homeCaptured;
        private Vector2 layoutHome;
        private bool playingEvolution;
        private RectTransform RootRect => (RectTransform)transform;
        public Vector3 GroundWorld => transform.TransformPoint(
            new Vector3(Width * 0.5f, -(Height - 8f), 0f));
        public Vector3 DamageNumberWorld => transform.TransformPoint(
            new Vector3(Width * 0.5f, 4f + (Unit != null ? Unit.Data.hudLift : 0f), 0f));
        public Vector3 VisualCenterWorld => transform.TransformPoint(
            new Vector3(Width * 0.5f, Unit != null && Unit.Data.hudLift > 0f
                ? -(Height - 8f) + (Height - 91f) * Unit.Data.displayBodyScale * .5f : -Height * 0.63f, 0f));

        public static CharacterView Create(Transform parent, Font font, Sprite shadowSprite = null)
        {
            var root = UiFactory.Rect(parent, "CharacterView", 0, 0, Width, Height);
            var view = root.gameObject.AddComponent<CharacterView>();

            // 완전히 투명하지만 마우스 클릭은 가능한 영역입니다.
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = new Color(1f, 1f, 1f, 0f);
            hit.raycastTarget = true;
            hit.canvasRenderer.cullTransparentMesh = false;

            view.shadow = UiFactory.Image(root, "GroundShadow", 42, Height - 24,
                Width - 84, 24, new Color(1f, 1f, 1f, 0.8f));
            view.shadow.sprite = shadowSprite;
            if (shadowSprite == null) view.shadow.color = new Color(0f, 0f, 0f, 0.25f);

            // 선택 가능한 캐릭터에만 발밑 표시를 띄웁니다.
            view.targetMark = UiFactory.Image(root, "TargetMark", 45, Height - 6,
                Width - 90, 4, UiFactory.Amber);
            view.targetMark.gameObject.SetActive(false);
            view.attackGroup = root.gameObject.AddComponent<CanvasGroup>();
            view.attackPointer = UiFactory.Label(root, "AttackTarget", "→", font, 27,
                -24, 0, 34, 34, new Color32(255, 70, 65, 255), TextAnchor.MiddleCenter);
            view.attackPointer.fontStyle = FontStyle.Bold;
            AddOutline(view.attackPointer);
            view.attackPointer.gameObject.SetActive(false);

            view.motionRoot = UiFactory.Rect(root, "CombatSprite", 0, 83, Width, Height - 88);
            view.spriteImage = UiFactory.Image(view.motionRoot, "CharacterArt",
                0, 0, Width, Height - 88, Color.white);
            view.spriteImage.preserveAspect = true;
            view.whiteFlashShader = Shader.Find("BattleSystem/WhiteFlashUI");
            view.targetOutline = view.spriteImage.gameObject.AddComponent<Outline>();
            view.targetOutline.effectColor = new Color(1f, 0.84f, 0.22f, 1f);
            view.targetOutline.effectDistance = new Vector2(4.5f, -4.5f);
            view.targetOutline.useGraphicAlpha = false;
            view.targetOutline.enabled = false;

            // 체력/방어막 바가 위쪽, 이름은 그 아래에 표시됩니다.
            view.nameLabel = UiFactory.Label(root, "Name", "캐릭터", font, 23,
                12, 55, Width - 24, 32, UiFactory.Ink, TextAnchor.MiddleCenter, true);
            view.nameLabel.fontStyle = FontStyle.Bold;
            AddOutline(view.nameLabel);

            view.health = HealthBar.Create(root, font, 10, 0, Width - 20, 55);

            view.stateLabel = UiFactory.Label(root, "Status", "", font, 16,
                8, 89, Width - 16, 25, UiFactory.Amber, TextAnchor.MiddleCenter, true);
            AddOutline(view.stateLabel);
            view.statusIcons = new[]
            {
                StatusIconView.Create(root, font, EffectType.AttackUp),
                StatusIconView.Create(root, font, EffectType.AttackDown),
                StatusIconView.Create(root, font, EffectType.Stun),
                StatusIconView.Create(root, font, EffectType.DamageOverTime),
                StatusIconView.Create(root, font, EffectType.Taunt)
            };
            return view;
        }

        // 예전에 만든 프리팹에는 도발 아이콘이 없어서 실행 중에 하나 붙인다
        private void EnsureTauntIcon()
        {
            if (statusIcons == null || nameLabel == null) return;
            foreach (var icon in statusIcons) if (icon != null && icon.Type == EffectType.Taunt) return;
            var added = StatusIconView.Create(transform, nameLabel.font, EffectType.Taunt);
            var list = new System.Collections.Generic.List<StatusIconView>(statusIcons) { added };
            statusIcons = list.ToArray();
        }

        private static void AddOutline(Text label)
        {
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.04f, 0.06f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        public void Bind(BattleUI owner, CharacterUnit unit, bool selectable)
        {
            ui = owner;
            bool changed = Unit != unit;
            if (changed)
            {
                StopMotion();
                StopTravel(true);
                if (!homeCaptured) { layoutHome = RootRect.anchoredPosition; homeCaptured = true; }
            }
            Unit = unit;
            gameObject.SetActive(unit != null);
            if (unit == null) return;

            nameLabel.text = unit.DisplayName;
            if (changed)
            {
                RootRect.anchoredPosition = layoutHome + unit.Data.battlePositionOffset;
                float lift = unit.Data.hudLift;
                ((RectTransform)health.transform).anchoredPosition = new Vector2(10f, lift);
                UiFactory.Place(nameLabel.rectTransform, 12f, 55f - lift, Width - 24f, 32f);
                UiFactory.Place(stateLabel.rectTransform, 8f, (unit.Dragon != null ? -32f : 89f) - lift, Width - 16f, 25f);
                spriteImage.raycastTarget = unit.Data.displayBodyScale > 1.5f;
                hitFlash = 0f;
                shadow.enabled = true;
                SetPortalHudVisible(true);
                PlayIdle();
            }
            RefreshSpriteColor();

            nameLabel.color = !unit.IsAlive ? UiFactory.Muted
                : selectable ? UiFactory.Amber
                : unit.IsAlly ? UiFactory.Cyan : UiFactory.Red;
            selectableTarget = selectable;
            if (targetOutline == null && spriteImage != null)
            {
                targetOutline = spriteImage.gameObject.GetComponent<Outline>();
                if (targetOutline == null) targetOutline = spriteImage.gameObject.AddComponent<Outline>();
                targetOutline.effectColor = new Color(1f, 0.84f, 0.22f, 1f);
                targetOutline.effectDistance = new Vector2(4.5f, -4.5f);
                targetOutline.useGraphicAlpha = false;
            }
            RefreshTargetState();

            stateLabel.text = !unit.IsAlive ? "전투 불능" : "";
            if (unit.IsAlive && unit.Dragon != null)
            {
                if (unit.Dragon.ArrowReady) stateLabel.text = "매화 화살 준비";
                else if (unit.Dragon.ScaleTurns > 0) stateLabel.text = $"역린 {unit.Dragon.AccumulatedDamage}/100 · {unit.Dragon.ScaleTurns}턴";
                else if (unit.Dragon.AccumulatedDamage > 0) stateLabel.text = $"역린 누적 {unit.Dragon.AccumulatedDamage}/100";
            }
            int hollowStacks = unit.IsAlive && BattleLoadout.Current != null ? BattleLoadout.Current.HollowStacks(unit) : 0;
            if (hollowStacks > 0) stateLabel.text = (stateLabel.text.Length > 0 ? stateLabel.text + " · " : "") + $"허식 {hollowStacks}/{BattleLoadout.HollowExecute}";
            stateLabel.color = UiFactory.Red;
            bool taunting = false, gazed = false;
            if (unit.IsAlive)
                foreach (var st in unit.Statuses)
                    if (st.RemainingTurns > 0) { taunting |= st.Type == EffectType.Taunt; gazed |= st.IsGaze; }
            if (taunting) stateLabel.text = (stateLabel.text.Length > 0 ? stateLabel.text + " · " : "") + "도발 중";
            if (gazed) stateLabel.text = (stateLabel.text.Length > 0 ? stateLabel.text + " · " : "") + "꽈리의 시선";
            EnsureTauntIcon();
            if (statusIcons != null)
            {
                var visible = new System.Collections.Generic.List<StatusIconView>();
                foreach (StatusIconView icon in statusIcons)
                    if (icon != null && icon.Bind(owner, unit.Statuses)) visible.Add(icon);
                const float gap = 4f;
                float width = visible.Count * StatusIconView.Size + Mathf.Max(0, visible.Count - 1) * gap;
                for (int i = 0; i < visible.Count; i++)
                    UiFactory.Place(visible[i].Rect, (Width - width) * 0.5f + i * (StatusIconView.Size + gap),
                        89f - unit.Data.hudLift, StatusIconView.Size, StatusIconView.Size);
            }
            health.Bind(unit);
        }

        public void SetInteractionState(bool active, bool participating, bool targeted)
        {
            interactionActive = active;
            interactionParticipant = participating;
            primaryAttackTarget = targeted;
            RefreshTargetState();
        }

        private void RefreshTargetState()
        {
            bool living = Unit != null && Unit.IsAlive;
            bool attackTarget = interactionActive && primaryAttackTarget && living;
            bool selectable = selectableTarget && living;
            if (attackGroup == null) attackGroup = GetComponent<CanvasGroup>();
            if (attackGroup == null) attackGroup = gameObject.AddComponent<CanvasGroup>();
            attackGroup.alpha = interactionActive && Unit != null && !interactionParticipant ? 0.42f : 1f;
            Color mark = attackTarget ? new Color32(255, 68, 65, 255) : UiFactory.Amber;
            if (targetMark != null)
            {
                targetMark.color = mark;
                targetMark.gameObject.SetActive(attackTarget || selectable);
            }
            if (targetOutline != null)
            {
                targetOutline.effectColor = mark;
                targetOutline.enabled = attackTarget || selectable;
            }
            if (attackPointer != null) attackPointer.gameObject.SetActive(attackTarget);
        }

        private void FitSpriteToGround(Sprite sprite)
        {
            float availableW = Width - 8f;
            float availableH = Height - 91f;
            float w = availableW, h = availableH;
            if (sprite != null && Unit != null && Unit.Data.idleMotion != null
                && Unit.Data.idleMotion.HasFrames && sprite.rect.height > 0)
            {
                // 원본 투명 여백을 잘라내지 않고 캐릭터 발 위치를 고정합니다.
                // 해상도가 다른 피격 프레임도 비율이 같으면 위치가 유지됩니다.
                var data = Unit.Data;
                h = availableH * data.displayBodyScale / Mathf.Max(0.1f, data.idleHeightFraction);
                w = h * sprite.rect.width / sprite.rect.height;
                UiFactory.Place(spriteImage.rectTransform,
                    Width * 0.5f - w * data.poseAnchor.x,
                    availableH - h * data.poseAnchor.y, w, h);
                return;
            }
            if (sprite != null && sprite.rect.width > 0f && sprite.rect.height > 0f)
            {
                float scale = Mathf.Min(availableW / sprite.rect.width,
                    availableH / sprite.rect.height);
                w = sprite.rect.width * scale;
                h = sprite.rect.height * scale;
            }

            // 서로 다른 비율의 캐릭터 그림도 아래쪽 발 위치를 맞춥니다.
            UiFactory.Place(spriteImage.rectTransform, (Width - w) / 2f,
                availableH - h, w, h);
        }

        private void ApplySprite(Sprite sprite)
        {
            if (spriteImage == null) return;
            spriteImage.sprite = sprite;
            FitSpriteToGround(sprite);
        }

        private void RefreshSpriteColor()
        {
            if (Unit == null || spriteImage == null) return;
            bool flash = hitFlash > 0f && spriteImage.sprite != null;
            if (flash && whiteFlashMaterial == null)
            {
                if (whiteFlashShader == null) whiteFlashShader = Shader.Find("BattleSystem/WhiteFlashUI");
                if (whiteFlashShader != null && whiteFlashShader.isSupported)
                    whiteFlashMaterial = new Material(whiteFlashShader);
            }
            if (flash && whiteFlashMaterial != null && !flashing)
            {
                regularMaterial = spriteImage.material;
                spriteImage.material = whiteFlashMaterial;
                flashing = true;
            }
            else if (!flash && flashing)
            {
                spriteImage.material = regularMaterial;
                flashing = false;
            }
            if (flash) spriteImage.color = Color.white;
            else if (!Unit.IsAlive) spriteImage.color = new Color(0.48f, 0.48f, 0.48f, 0.55f);
            else spriteImage.color = spriteImage.sprite == null
                ? (Color)(Unit.IsAlly ? UiFactory.Cyan : UiFactory.Red)
                : Unit.Dragon != null && Unit.Dragon.Evolved && !playingEvolution ? new Color(1f, .16f, .16f) : Color.white;
        }

        private void PlayIdle()
        {
            controlledPortalPose = false;
            controlledExactPose = false;
            playingEvolution = false;
            if (spriteImage != null) spriteImage.enabled = true;
            frameTime = 0f;
            playOnce = false;
            activeMotion = Unit == null ? null : Unit.Data.idleMotion;
            if (Unit == null) return;
            Sprite first = activeMotion != null ? activeMotion.At(0f, true) : null;
            ApplySprite(first != null ? first : Unit.Data.battleSprite);
        }

        private void PlayOnce(SpriteMotion sequence)
        {
            if (sequence == null || !sequence.HasFrames) return;
            activeMotion = sequence;
            frameTime = 0f;
            playOnce = true;
            ApplySprite(sequence.At(0f, false));
        }

        public void PlaySkill(SkillData skill)
        {
            if (Unit == null || !Unit.IsAlive || skill == null) return;
            playingEvolution = Unit.Dragon != null && skill == Unit.Data.ultimateSkill;
            if (skill.HasPortalTimeline)
            {
                controlledPortalPose = true;
                activeMotion = null;
                ApplySprite(skill.bodyMotion.frames[0]);
            }
            else if (skill.bodyMotion != null && skill.bodyMotion.HasFrames)
            {
                controlledExactPose = true;
                activeMotion = null;
                ApplySprite(skill.bodyMotion.frames[0]);
            }
            else if (!skill.projectileFromAbove && (skill.castEffect == null || !skill.castEffect.HasFrames))
                PlayLunge();
        }

        public void SetExactSkillFrame(SkillData skill, int frame)
        {
            if (!controlledExactPose || skill == null || skill.bodyMotion == null || !skill.bodyMotion.HasFrames) return;
            int index = Mathf.Clamp(frame, 0, skill.bodyMotion.frames.Length - 1);
            ApplySprite(skill.bodyMotion.frames[index]);
            spriteImage.enabled = spriteImage.sprite != null;
        }

        public void EndExactSkillPose()
        {
            if (controlledExactPose) PlayIdle();
        }

        public void SetPortalFrame(SkillData skill, int frame)
        {
            if (!controlledPortalPose || skill == null || !skill.HasPortalTimeline) return;
            int index = Mathf.Clamp(frame, 0, skill.bodyMotion.frames.Length - 1);
            ApplySprite(skill.bodyMotion.frames[index]);
            int number = index + 1;
            // 투명 이미지가 Import 과정에서 null이 되더라도 네모가 보이지 않게 합니다.
            bool blank = number == skill.teleportDepartureFrame ||
                number == skill.teleportReturnFrame || spriteImage.sprite == null;
            spriteImage.enabled = !blank;
            // 포탈 참격 구간에는 캐릭터 본체 대신 포탈 효과만 보여 줍니다.
            bool vanished = number >= skill.teleportDepartureFrame && number <= skill.teleportReturnFrame;
            shadow.enabled = !vanished;
            SetPortalHudVisible(!vanished);
        }

        private void SetPortalHudVisible(bool visible)
        {
            if (health != null) health.gameObject.SetActive(visible);
            if (nameLabel != null) nameLabel.enabled = visible;
            if (stateLabel != null) stateLabel.enabled = visible;
            if (statusIcons != null)
                foreach (var icon in statusIcons)
                    if (icon != null)
                    {
                        var group = icon.GetComponent<CanvasGroup>();
                        if (group == null) group = icon.gameObject.AddComponent<CanvasGroup>();
                        group.alpha = visible ? 1f : 0f;
                        group.blocksRaycasts = visible;
                    }
        }

        public void SnapToTarget(CharacterView target, float stopDistance)
        {
            if (target == null || Unit == null) return;
            StopMotion();
            StopTravel(true);
            travelHome = RootRect.anchoredPosition;
            isAway = true;
            Vector2 from = transform.parent.InverseTransformPoint(GroundWorld);
            Vector2 to = transform.parent.InverseTransformPoint(target.GroundWorld);
            float direction = Unit.IsAlly ? -1f : 1f;
            RootRect.anchoredPosition = travelHome + (to - from) + new Vector2(direction * stopDistance, 0f);
        }

        public void SnapHome() => StopTravel(true);

        public void EndPortalPose()
        {
            if (!controlledPortalPose) return;
            SnapHome();
            shadow.enabled = true;
            SetPortalHudVisible(true);
            PlayIdle();
        }

        public void PlayHit()
        {
            if (Unit == null) return;
            // 히트스톱 첫 프레임에 피격 그림(또는 짧은 밀림)을 바로 표시합니다.
            if (Unit.Data.hitMotion != null && Unit.Data.hitMotion.HasFrames)
            {
                controlledExactPose = false;
                if (spriteImage != null) spriteImage.enabled = true;
                PlayOnce(Unit.Data.hitMotion);
            }
            // 피격 시퀀스의 첫 그림이 대기 그림과 같더라도 바로 맞는 느낌을 줍니다.
            bool hasHitMotion = Unit.Data.hitMotion != null && Unit.Data.hitMotion.HasFrames;
            StopMotion();
            motionHome = motionRoot.anchoredPosition;
            float push = hasHitMotion ? 8f : 16f;
            motion = StartCoroutine(HitRecoil(Unit.IsAlly ? -push : push));
            hitFlash = 0.095f;
            RefreshSpriteColor();
        }

        private void Update()
        {
            if (Unit == null) return;
            float dt = ui != null ? ui.PresentationDeltaTime : Time.deltaTime;
            if (hitFlash > 0f) hitFlash = Mathf.Max(0f, hitFlash - dt);
            RefreshSpriteColor();
            if (activeMotion == null || !activeMotion.HasFrames || dt <= 0f) return;
            if (!playOnce && !Unit.IsAlive) return;
            frameTime += dt;
            if (playOnce && frameTime >= activeMotion.Duration)
            {
                PlayIdle();
                return;
            }
            if (!playOnce && activeMotion.Duration > 0f)
                frameTime %= activeMotion.Duration;
            Sprite next = activeMotion.At(frameTime, !playOnce);
            if (next != null && spriteImage.sprite != next) ApplySprite(next);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Unit != null)
                ui?.OnCharacterClicked(Unit);
        }

        public void PlayLunge()
        {
            if (Unit == null || !Unit.IsAlive || !isActiveAndEnabled) return;
            StopMotion();
            motionHome = motionRoot.anchoredPosition;
            motion = StartCoroutine(Lunge(Unit.IsAlly ? 46f : -46f));
        }

        private IEnumerator Lunge(float offset)
        {
            float elapsed = 0f;
            const float duration = 0.32f;
            while (elapsed < duration)
            {
                elapsed += ui != null ? ui.PresentationDeltaTime : Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                motionRoot.anchoredPosition = motionHome
                    + new Vector2(Mathf.Sin(t * Mathf.PI) * offset, 0f);
                yield return null;
            }
            motionRoot.anchoredPosition = motionHome;
            motion = null;
        }

        private IEnumerator HitRecoil(float offset)
        {
            const float duration = 0.20f;
            float elapsed = 0f;
            // 첫 화면에서 즉시 뒤로 밀리고, 히트스톱이 끝난 뒤 제자리로 돌아옵니다.
            while (elapsed < duration)
            {
                float t = 1f - Mathf.Clamp01(elapsed / duration);
                motionRoot.anchoredPosition = motionHome + new Vector2(Mathf.Round(offset * t * t), 0f);
                yield return null;
                elapsed += ui != null ? ui.PresentationDeltaTime : Time.deltaTime;
            }
            motionRoot.anchoredPosition = motionHome;
            motion = null;
        }

        private void StopMotion()
        {
            if (motion != null)
            {
                StopCoroutine(motion);
                motion = null;
                motionRoot.anchoredPosition = motionHome;
            }
        }

        public void TravelTo(CharacterView target, float seconds, float stopDistance)
        {
            if (target == null || Unit == null || !Unit.IsAlive) return;
            StopMotion();
            StopTravel(true);
            travelHome = RootRect.anchoredPosition;
            isAway = true;
            Vector2 from = transform.parent.InverseTransformPoint(GroundWorld);
            Vector2 to = transform.parent.InverseTransformPoint(target.GroundWorld);
            float direction = Unit.IsAlly ? -1f : 1f;
            Vector2 destination = travelHome + (to - from) + new Vector2(direction * stopDistance, 0f);
            travel = StartCoroutine(TravelRoutine(destination, seconds, false));
        }

        public void ReturnFromTravel(float seconds)
        {
            if (!isAway) return;
            StopTravel(false);
            travel = StartCoroutine(TravelRoutine(travelHome, seconds, true));
        }

        private IEnumerator TravelRoutine(Vector2 destination, float seconds, bool returning)
        {
            Vector2 start = RootRect.anchoredPosition;
            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, seconds);
            while (elapsed < duration)
            {
                RootRect.anchoredPosition = Vector2.Lerp(start, destination,
                    Mathf.SmoothStep(0f, 1f, elapsed / duration));
                yield return null;
                elapsed += ui != null ? ui.PresentationDeltaTime : Time.deltaTime;
            }
            RootRect.anchoredPosition = destination;
            travel = null;
            if (returning) isAway = false;
        }

        private void StopTravel(bool restore)
        {
            if (travel != null)
            {
                StopCoroutine(travel);
                travel = null;
            }
            if (restore && isAway)
            {
                RootRect.anchoredPosition = travelHome;
                isAway = false;
            }
        }

        private void OnDisable()
        {
            StopMotion(); StopTravel(true);
            controlledExactPose = false;
            if (controlledPortalPose)
            {
                controlledPortalPose = false;
                if (spriteImage != null) spriteImage.enabled = true;
                if (shadow != null) shadow.enabled = true;
                SetPortalHudVisible(true);
            }
            hitFlash = 0f;
            if (flashing && spriteImage != null) spriteImage.material = regularMaterial;
            flashing = false;
        }
        private void OnDestroy()
        {
            if (whiteFlashMaterial != null) Destroy(whiteFlashMaterial);
        }
    }
}
