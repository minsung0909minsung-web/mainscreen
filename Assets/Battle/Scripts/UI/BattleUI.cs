using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BattleSystem
{
    // 전체 화면을 만들고 전투 규칙과 마우스 입력을 연결합니다.
    // 모든 배치는 1920 x 1080 기준입니다.
    public sealed class BattleUI : MonoBehaviour
    {
        public BattleManager manager;

        [Header("한국어 글꼴 (선택 - 비어 있으면 OS 글꼴 자동 탐색)")]
        public Font koreanFont;

        [Header("전투 배경 그림 (Sprite)")]
        public Sprite battlefieldBackground;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image backgroundUnderlay;
        [SerializeField] private RectTransform fieldRoot;
        [Header("피격 화면 흔들림")]
        [Range(0f, 20f)] public float shakePixels = 9f;
        [Range(0.05f, 0.5f)] public float shakeSeconds = 0.19f;
        private float shakeElapsed;
        private float shakeStrength;
        private Image timelineCast;
        private readonly Dictionary<CharacterUnit, Image> timelineEffects = new Dictionary<CharacterUnit, Image>();
        private readonly Dictionary<CharacterUnit, Image> timelineProjectiles = new Dictionary<CharacterUnit, Image>();
        private readonly Dictionary<CharacterUnit, Vector3> projectileOrigins = new Dictionary<CharacterUnit, Vector3>();
        private readonly Dictionary<CharacterUnit, int> pendingDamage = new Dictionary<CharacterUnit, int>();
        private readonly Dictionary<CharacterUnit, int> pendingShield = new Dictionary<CharacterUnit, int>(); // 방어막이 흡수한 양
        private PixelImpactFrames impactFrames;
        public float PresentationDeltaTime => manager != null ? manager.PresentationDeltaTime : Time.deltaTime;

        [SerializeField] private RectTransform layoutRoot;
        [SerializeField] private RectTransform handArea;
        [SerializeField] private RectTransform popupLayer;
        [SerializeField] private RectTransform effectLayer;
        [SerializeField] private RectTransform mergeLayer;
        [SerializeField] private GameObject partyPanel;
        [SerializeField] private Button[] partyButtons;
        [SerializeField] private Image[] partyPortraits;
        [SerializeField] private Text[] partyLabels;
        [SerializeField] private Text partyCount;
        [SerializeField] private Button partyStart;
        private readonly List<CharacterData> chosenParty = new List<CharacterData>();
        private bool pickerPrepared;
        [SerializeField] private CardView cardTemplate;
        [SerializeField] private CharacterView[] allyViews;
        [SerializeField] private CharacterView[] enemyViews;
        [SerializeField] private CardView[] handViews;
        [SerializeField] private SlotView[] slotViews;
        [SerializeField] private Text turnLabel;
        [SerializeField] private Text messageLabel;
        [SerializeField] private Text actionLabel;
        [SerializeField] private Text handLabel;
        [SerializeField] private UltimateGaugeView gaugeView;
        [SerializeField] private Button endTurnButton;
        [SerializeField] private Button ultimateButton;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button pauseButton;

        [SerializeField] private GameObject infoPanel;
        [SerializeField] private Image infoPortrait;
        [SerializeField] private Text infoName;
        [SerializeField] private Text infoHealth;
        [SerializeField] private CardView[] infoCards;
        [SerializeField] private Button closeInfoButton;

        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseRestartButton;
        [SerializeField] private Button pauseForfeitButton;

        [SerializeField] private GameObject resultPanel;
        [SerializeField] private Text resultTitle;
        [SerializeField] private Text resultMessage;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button restartButton;

        [SerializeField] private RectTransform tooltipPanel;
        [SerializeField] private Text tooltipText;
        [SerializeField] private SkillMotionPreview tooltipPreview;
        [SerializeField] private RectTransform statusTooltipPanel;
        [SerializeField] private Text statusTooltipText;
        private StatusIconView statusTooltipOwner;

        private Font runtimeFont;
        private bool ownsFont;
        private CardView tooltipOwner;
        private CardView dragOrigin;
        private CardView dragGhost;
        private Vector2 dragCenterOffset;
        private readonly Queue<CardMergeEvent> mergeQueue = new Queue<CardMergeEvent>();
        private readonly HashSet<CardInstance> hiddenMergeResults = new HashSet<CardInstance>();
        private bool mergeBusy;
        private sealed class ReturnMotion
        {
            public CardInstance Card;
            public Vector2 Origin;
            public float OriginScale;
            public Vector2 Destination;
            public CardView Ghost;
        }
        private HandManager previousHand;
        private CharacterUnit infoUnit;

        private const float HandGap = 8f;
        private const float MaxHandScale = 1.08f;
        private const float UnitScale = 0.90f;

        public bool CanInspect => manager != null && manager.CanInteract
            && !manager.IsPaused && !manager.HasEnded && !mergeBusy;

        // 에디터의 자동 생성 도구가 이 함수를 한 번 호출합니다.
        public void BuildLayout(Font editorFont, CardView cardPrefab,
            CharacterView characterPrefab, SlotView slotPrefab, Sprite fieldBackground = null)
        {
            cardTemplate = cardPrefab;

            battlefieldBackground = fieldBackground;
            // 아래쪽 고정 배경은 흔들림 때 화면 가장자리에 빈 틈이 생기지 않게 합니다.
            backgroundUnderlay = UiFactory.Fill(transform, "BattlefieldUnderlay",
                fieldBackground == null ? (Color)UiFactory.Background : Color.white, true);
            backgroundUnderlay.sprite = fieldBackground;
            backgroundUnderlay.preserveAspect = false;

            layoutRoot = UiFactory.Rect(transform, "BattleLayout", 0, 0, 1920, 1080);
            layoutRoot.anchorMin = layoutRoot.anchorMax = new Vector2(0.5f, 0.5f);
            layoutRoot.pivot = new Vector2(0f, 1f);
            layoutRoot.anchoredPosition = new Vector2(-960f, 540f);

            // 카메라 자체를 확대하거나 회전하지 않고 전투 그림 층만 정수 픽셀로 흔듭니다.
            fieldRoot = UiFactory.Rect(layoutRoot, "BattlefieldMotion", 0, 0, 1920, 1080);
            backgroundImage = UiFactory.Image(fieldRoot, "BattlefieldBackground", 0, 0, 1920, 1080,
                fieldBackground == null ? (Color)UiFactory.Background : Color.white);
            backgroundImage.sprite = fieldBackground;
            backgroundImage.preserveAspect = false;
            MakeTeams(editorFont, characterPrefab);
            effectLayer = UiFactory.Rect(fieldRoot, "SkillEffects", 0, 0, 1920, 1080);
            MakeHeader(editorFont);
            MakeCenter(editorFont, cardPrefab, slotPrefab);
            MakeHand(editorFont, cardPrefab);
            mergeLayer = UiFactory.Rect(layoutRoot, "CardMergeEffects", 0, 0, 1920, 1080);

            popupLayer = UiFactory.Rect(layoutRoot, "DamagePopupLayer", 0, 0, 1920, 1080);

            MakeInfoPanel(editorFont, cardPrefab);
            MakePausePanel(editorFont);
            MakeResultPanel(editorFont);
            MakePartyPanel(editorFont);
            MakeTooltip(editorFont);
            MakeStatusTooltip(editorFont);
        }

        private void MakeHeader(Font font)
        {
            // 작은 상단 HUD만 사용해 전투 배경을 가리지 않습니다.
            UiFactory.Image(layoutRoot, "TurnHud", 24, 16, 308, 72,
                new Color(0.03f, 0.07f, 0.10f, 0.77f));
            var title = UiFactory.Label(layoutRoot, "Title", "연구소 탈출", font, 27,
                36, 12, 284, 40, UiFactory.Ink);
            title.fontStyle = FontStyle.Bold;
            turnLabel = UiFactory.Label(layoutRoot, "TurnNumber", "전투 준비", font, 21,
                36, 53, 284, 34, UiFactory.Cyan, TextAnchor.MiddleLeft, true);

            UiFactory.Image(layoutRoot, "MessageBackdrop", 470, 16, 980, 47,
                new Color(0.03f, 0.08f, 0.11f, 0.62f));
            messageLabel = UiFactory.Label(layoutRoot, "BattleMessage", "전투 준비 중", font, 24,
                483, 16, 954, 47, UiFactory.Ink, TextAnchor.MiddleCenter, true);

            pauseButton = UiFactory.Button(layoutRoot, "PauseButton", "일시정지", font,
                1716, 18, 180, 60, new Color32(20, 44, 128, 255));
        }

        private void MakeTeams(Font font, CharacterView template)
        {
            allyViews = new CharacterView[3];
            enemyViews = new CharacterView[3];

            // 사진의 앞 1명 / 뒤 위·아래 2명 배치입니다.
            // 좌표는 1920×1080 기준의 캐릭터 중심 X와 발밑 Y입니다.
            Vector2[] allyGround = { new Vector2(635f, 780f),
                new Vector2(370f, 665f), new Vector2(170f, 830f) };
            Vector2[] enemyGround = { new Vector2(1215f, 735f),
                new Vector2(1465f, 645f), new Vector2(1715f, 765f) };

            // 먼저 먼 위쪽, 그 다음 가운데, 마지막 아래쪽을 그려 원근을 유지합니다.
            int[] drawOrder = { 1, 0, 2 };
            foreach (int i in drawOrder)
            {
                allyViews[i] = MakeCharacter(template, font,
                    allyGround[i].x - CharacterView.Width * UnitScale * 0.5f,
                    allyGround[i].y - CharacterView.Height * UnitScale);
                enemyViews[i] = MakeCharacter(template, font,
                    enemyGround[i].x - CharacterView.Width * UnitScale * 0.5f,
                    enemyGround[i].y - CharacterView.Height * UnitScale);
                allyViews[i].name = "Ally_" + (i + 1);
                enemyViews[i].name = "Enemy_" + (i + 1);
                allyViews[i].gameObject.SetActive(false);
                enemyViews[i].gameObject.SetActive(false);
            }
        }

        private CharacterView MakeCharacter(CharacterView template, Font font, float x, float y)
        {
            Transform parent = fieldRoot != null ? fieldRoot : layoutRoot;
            var view = template == null ? CharacterView.Create(parent, font)
                : Instantiate(template, parent, false);

            UiFactory.Place((RectTransform)view.transform, x, y,
                CharacterView.Width, CharacterView.Height);
            view.transform.localScale = Vector3.one * UnitScale;
            return view;
        }

        private void MakeCenter(Font font, CardView cardPrefab, SlotView slotPrefab)
        {
            // 스케치의 중앙 위쪽에 반투명한 사용 예약 카드 3칸을 둡니다.
            var title = UiFactory.Label(layoutRoot, "QueueTitle", "사용할 카드", font, 24,
                696, 65, 528, 37, UiFactory.Ink, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            var outline = title.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            slotViews = new SlotView[BattleSettings.QueueSlotCount];
            const float slotScale = 0.96f;
            const float gap = 20f;
            float slotStartX = (1920f - (SlotView.Width * slotScale * slotViews.Length
                + gap * (slotViews.Length - 1))) * 0.5f;

            for (int i = 0; i < slotViews.Length; i++)
            {
                SlotView slot = slotPrefab == null ? SlotView.Create(layoutRoot, font, cardPrefab)
                    : Instantiate(slotPrefab, layoutRoot, false);

                var rect = (RectTransform)slot.transform;
                UiFactory.Place(rect, slotStartX + i * (SlotView.Width * slotScale + gap),
                    104, SlotView.Width, SlotView.Height);
                rect.localScale = Vector3.one * slotScale;
                slot.name = "ActionSlot_" + (i + 1);
                slot.Bind(this, i, null);
                slotViews[i] = slot;
            }

            // 손패 뒤의 전체 판을 만들지 않습니다. 그림 위에 카드와 조작 버튼만 표시합니다.
            actionLabel = UiFactory.Label(layoutRoot, "ActionPoints", "행동횟수  3 / 3", font, 29,
                20, 842, 380, 60, UiFactory.Cyan);
            actionLabel.fontStyle = FontStyle.Bold;
            AddTextOutline(actionLabel);
            gaugeView = UltimateGaugeView.Create(layoutRoot, font, 20, 997, 525, 68);
            foreach (Text label in gaugeView.GetComponentsInChildren<Text>(true))
                AddTextOutline(label);

            cancelButton = UiFactory.Button(layoutRoot, "CancelSelection", "선택 취소", font,
                20, 920, 148, 64, new Color32(28, 40, 96, 255));
            ultimateButton = UiFactory.Button(layoutRoot, "UltimateButton", "궁극기", font,
                178, 920, 145, 64, new Color32(129, 92, 47, 255));
            endTurnButton = UiFactory.Button(layoutRoot, "EndTurnButton", "턴 종료", font,
                333, 920, 212, 64, new Color32(26, 74, 178, 255));
        }

        private static void AddTextOutline(Text label)
        {
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.92f);
            outline.effectDistance = new Vector2(1.8f, -1.8f);
        }

        private float GetHandCardScale(int count)
        {
            if (handArea == null) return MaxHandScale;
            // 손패가 한 장이든 일곱 장이든 같은 크기입니다.
            int capacity = BattleSettings.MaxHandSize;
            float widthScale = (handArea.rect.width - (capacity - 1) * HandGap)
                / (capacity * CardView.Width);
            float heightScale = (handArea.rect.height - 6f) / CardView.Height;
            return Mathf.Min(MaxHandScale, Mathf.Min(widthScale, heightScale));
        }

        private void MakeHand(Font font, CardView template)
        {
            handLabel = UiFactory.Label(layoutRoot, "HandCount", "손패 0 / " + BattleSettings.MaxHandSize, font, 19,
                570, 780, 260, 32, UiFactory.Cyan);
            AddTextOutline(handLabel);
            Text help = UiFactory.Label(layoutRoot, "HandHelp",
                "클릭: 사용  |  드래그: 이동  |  길게 클릭: 설명",
                font, 17, 900, 780, 996, 32, UiFactory.Ink, TextAnchor.MiddleRight);
            AddTextOutline(help);

            handArea = UiFactory.Rect(layoutRoot, "HandArea", 570, 817, 1326, 246);
            handViews = new CardView[BattleSettings.MaxHandSize];

            for (int i = 0; i < handViews.Length; i++)
            {
                handViews[i] = template == null ? CardView.Create(handArea, font)
                    : Instantiate(template, handArea, false);
                handViews[i].name = "HandCard_" + (i + 1);
                handViews[i].gameObject.SetActive(false);
            }
        }

        private RectTransform Modal(string name)
        {
            return UiFactory.Image(layoutRoot, name, 0, 0, 1920, 1080,
                new Color(0.03f, 0.05f, 0.08f, 0.84f), true).rectTransform;
        }

        private void MakeInfoPanel(Font font, CardView template)
        {
            RectTransform root = Modal("CharacterInfo");
            infoPanel = root.gameObject;
            var panel = UiFactory.Image(root, "Window", 407, 165, 1106, 750, UiFactory.PanelColor);

            infoName = UiFactory.Label(panel.transform, "Name", "캐릭터", font, 42,
                43, 28, 830, 66, UiFactory.Ink);
            infoName.fontStyle = FontStyle.Bold;

            closeInfoButton = UiFactory.Button(panel.transform, "Close", "닫기", font,
                910, 32, 154, 57, new Color32(28, 40, 96, 255));

            var portraitBack = UiFactory.Image(panel.transform, "PortraitBackground",
                45, 121, 198, 216, UiFactory.Background);
            infoPortrait = UiFactory.Image(portraitBack.transform, "Portrait",
                9, 9, 180, 198, Color.white);
            infoPortrait.preserveAspect = true;

            infoHealth = UiFactory.Label(panel.transform, "Health", "", font, 22,
                43, 352, 200, 160, UiFactory.Ink, TextAnchor.UpperLeft, true);
            UiFactory.Label(panel.transform, "SkillsTitle", "스킬 / 궁극기", font, 26,
                271, 120, 790, 42, UiFactory.Cyan);

            infoCards = new CardView[4];

            for (int i = 0; i < infoCards.Length; i++)
            {
                CardView preview = template == null ? CardView.Create(panel.transform, font)
                    : Instantiate(template, panel.transform, false);
                UiFactory.Place(preview.Rect, 271 + i * 190, 182, CardView.Width, CardView.Height);
                infoCards[i] = preview;
            }

            UiFactory.Label(panel.transform, "InfoHelp",
                "스킬 카드를 0.5초 이상 누르면 자세한 효과를 확인할 수 있습니다.",
                font, 23, 270, 405, 795, 100, UiFactory.Muted, TextAnchor.UpperLeft, true);

            infoPanel.SetActive(false);
        }

        private void MakePausePanel(Font font)
        {
            var root = Modal("PausePanel");
            pausePanel = root.gameObject;
            var box = UiFactory.Image(root, "Window", 665, 240, 590, 600, UiFactory.PanelColor);
            var title = UiFactory.Label(box.transform, "Title", "일시정지", font, 42,
                25, 30, 540, 85, UiFactory.Ink, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            resumeButton = UiFactory.Button(box.transform, "Resume", "재개", font,
                80, 149, 430, 90, new Color32(26, 74, 178, 255));
            pauseRestartButton = UiFactory.Button(box.transform, "Restart", "다시 시작", font,
                80, 275, 430, 90, new Color32(91, 54, 63, 255));
            pauseForfeitButton = UiFactory.Button(box.transform, "Forfeit", "포기하고 나가기", font,
                80, 401, 430, 90, new Color32(120, 34, 38, 255));
            UiFactory.Label(box.transform, "Help", "다시 시작하면 아군 체력이 전부 회복됩니다.\n포기하면 패배로 끝납니다.",
                font, 20, 30, 505, 530, 84, UiFactory.Muted, TextAnchor.MiddleCenter, true);
            pausePanel.SetActive(false);
        }

        private void MakeResultPanel(Font font)
        {
            var root = Modal("ResultPanel");
            resultPanel = root.gameObject;
            var box = UiFactory.Image(root, "Window", 625, 292, 670, 496, UiFactory.PanelColor);
            resultTitle = UiFactory.Label(box.transform, "Result", "전투 종료", font, 67,
                30, 35, 610, 130, UiFactory.Ink, TextAnchor.MiddleCenter, true);
            resultTitle.fontStyle = FontStyle.Bold;
            resultMessage = UiFactory.Label(box.transform, "Message", "", font, 27,
                42, 175, 586, 110, UiFactory.Muted, TextAnchor.MiddleCenter, true);
            nextButton = UiFactory.Button(box.transform, "NextBattle", "다음 전투", font,
                90, 323, 490, 88, new Color32(26, 74, 178, 255));
            restartButton = UiFactory.Button(box.transform, "Restart", "다시 시작", font,
                90, 323, 490, 88, new Color32(121, 56, 68, 255));
            resultPanel.SetActive(false);
        }

        private void MakePartyPanel(Font font)
        {
            RectTransform root = Modal("PartySelection");
            partyPanel = root.gameObject;
            var box = UiFactory.Image(root, "Window", 320, 225, 1280, 630, UiFactory.PanelColor);
            UiFactory.Label(box.transform, "Title", "출전할 아군 3명을 선택하세요", font, 38,
                28, 24, 1224, 64, UiFactory.Ink, TextAnchor.MiddleCenter);
            partyCount = UiFactory.Label(box.transform, "Count", "3 / 3", font, 24,
                28, 91, 1224, 38, UiFactory.Cyan, TextAnchor.MiddleCenter);
            partyButtons = new Button[4];
            partyPortraits = new Image[4];
            partyLabels = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                var btn = UiFactory.Button(box.transform, "Member_" + (i + 1), "", font,
                    45 + 300 * i, 146, 280, 346, UiFactory.Background);
                partyButtons[i] = btn;
                partyPortraits[i] = UiFactory.Image(btn.transform, "Portrait", 15, 12, 250, 250, Color.white);
                partyPortraits[i].preserveAspect = true;
                partyLabels[i] = UiFactory.Label(btn.transform, "Name", "", font, 26,
                    8, 264, 264, 76, UiFactory.Ink, TextAnchor.MiddleCenter, true);
            }
            partyStart = UiFactory.Button(box.transform, "Start", "전투 시작", font,
                450, 523, 380, 72, new Color32(26, 74, 178, 255));
            partyPanel.SetActive(false);
        }

        private void ToggleParty(int index)
        {
            if (manager.settings == null || manager.settings.availableParty == null
                || index < 0 || index >= manager.settings.availableParty.Length) return;
            CharacterData data = manager.settings.availableParty[index];
            if (data == null) return;
            if (chosenParty.Contains(data)) chosenParty.Remove(data);
            else if (chosenParty.Count < BattleSettings.PartySize) chosenParty.Add(data);
            RefreshPartyPicker();
        }

        private void RefreshPartyPicker()
        {
            if (partyPanel == null) return;
            bool open = manager.NeedsPartySelection;
            partyPanel.SetActive(open);
            if (!open) return;
            var roster = manager.settings.availableParty;
            if (!pickerPrepared)
            {
                chosenParty.Clear();
                foreach (CharacterData data in roster)
                    if (data != null && !chosenParty.Contains(data) && chosenParty.Count < 3)
                        chosenParty.Add(data);
                pickerPrepared = true;
            }
            for (int i = 0; i < partyButtons.Length; i++)
            {
                CharacterData data = i < roster.Length ? roster[i] : null;
                partyButtons[i].gameObject.SetActive(data != null);
                if (data == null) continue;
                bool selected = chosenParty.Contains(data);
                partyButtons[i].image.color = selected ? (Color)new Color32(26, 74, 178, 255) : (Color)UiFactory.Background;
                partyPortraits[i].sprite = data.portraitSprite != null ? data.portraitSprite : data.battleSprite;
                partyLabels[i].text = data.displayName + (selected ? "\n선택됨" : "\n선택 안 함");
            }
            partyCount.text = chosenParty.Count + " / 3   ·   선택한 캐릭터를 다시 누르면 제외";
            partyStart.interactable = chosenParty.Count == BattleSettings.PartySize;
        }

        private void MakeTooltip(Font font)
        {
            var border = UiFactory.Image(layoutRoot, "CardTooltip", 0, 0, 930, 356, UiFactory.Amber);
            tooltipPanel = border.rectTransform;
            var inner = UiFactory.Image(tooltipPanel, "Background", 3, 3, 924, 350,
                new Color32(8, 16, 58, 255));
            tooltipPreview = SkillMotionPreview.Create(inner.transform, font);
            tooltipText = UiFactory.Label(inner.transform, "Description", "", font, 24,
                366, 14, 542, 322, UiFactory.Ink, TextAnchor.UpperLeft, true);
            var group = tooltipPanel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            tooltipPanel.gameObject.SetActive(false);
        }

        private void MakeStatusTooltip(Font font)
        {
            var bg = UiFactory.Image(layoutRoot, "StatusTooltip", 0, 0, 540, 90,
                new Color32(8, 16, 58, 249), false);
            statusTooltipPanel = bg.rectTransform;
            statusTooltipText = UiFactory.Label(bg.transform, "Description", "", font, 20,
                15, 10, 510, 70, Color.white, TextAnchor.MiddleLeft, false);
            statusTooltipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            statusTooltipText.resizeTextForBestFit = false;
            statusTooltipText.verticalOverflow = VerticalWrapMode.Truncate;
            var group = bg.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            statusTooltipPanel.gameObject.SetActive(false);
        }

        public void ShowStatusTooltip(StatusIconView icon)
        {
            if (statusTooltipPanel == null || icon == null || manager == null
                || manager.IsPaused || manager.HasEnded || dragOrigin != null) return;
            string description = icon.GetDescription();
            if (string.IsNullOrEmpty(description)) return;
            statusTooltipOwner = icon;
            statusTooltipText.text = description;
            // 늘어난 글자 크기와 실제 줄바꿈을 반영하여 툴팁 높이를 계산합니다.
            UiFactory.Place(statusTooltipText.rectTransform, 15f, 10f, 510f, 1000f);
            float height = Mathf.Clamp(statusTooltipText.preferredHeight + 24f, 62f, 1040f);
            Vector3 local = layoutRoot.InverseTransformPoint(icon.Rect.position);
            float x = Mathf.Clamp(local.x - 100f, 12f, 1920f - 552f);
            float top = -local.y;
            float y = top >= height + 10f ? top - height - 8f : top + 34f;
            y = Mathf.Clamp(y, 8f, Mathf.Max(8f, 1080f - height - 8f));
            UiFactory.Place(statusTooltipPanel, x, y, 540f, height);
            UiFactory.Place(statusTooltipText.rectTransform, 15f, 10f, 510f, height - 20f);
            statusTooltipPanel.SetAsLastSibling();
            statusTooltipPanel.gameObject.SetActive(true);
        }

        public void HideStatusTooltip(StatusIconView icon = null)
        {
            if (statusTooltipPanel == null || (icon != null && statusTooltipOwner != icon)) return;
            statusTooltipOwner = null;
            statusTooltipPanel.gameObject.SetActive(false);
        }

        private void Awake()
        {
            if (manager == null || layoutRoot == null)
            {
                Debug.LogError("[Battle] BattleUI가 설정되지 않았습니다. Tools > Build Battle Scene을 실행하세요.");
                enabled = false;
                return;
            }

            // 인스펙터에서 연결한 배경이 있으면 실행 때 적용합니다.
            if (backgroundImage != null)
            {
                backgroundImage.sprite = battlefieldBackground;
                backgroundImage.color = battlefieldBackground != null ? Color.white : (Color)UiFactory.Background;
            }

            if (backgroundUnderlay != null)
            {
                backgroundUnderlay.sprite = battlefieldBackground;
                backgroundUnderlay.color = battlefieldBackground != null ? Color.white : (Color)UiFactory.Background;
            }

            runtimeFont = koreanFont;
            if (runtimeFont == null)
            {
                runtimeFont = BattleFontUtility.CreateKoreanFont();
                ownsFont = runtimeFont != null;
            }

            if (runtimeFont == null)
            {
                runtimeFont = BattleFontUtility.BuiltIn();
                Debug.LogWarning("[Battle] 한글 글꼴을 찾지 못했습니다. BattleUI의 Korean Font에 한글 Font 에셋을 연결하세요.");
            }

            BattleFontUtility.Apply(transform, runtimeFont);
            endTurnButton.onClick.AddListener(() => manager.EndTurn());
            ultimateButton.onClick.AddListener(() => manager.BeginUltimateSelection());
            cancelButton.onClick.AddListener(manager.CancelSelection);
            pauseButton.onClick.AddListener(() => manager.SetPaused(true));
            resumeButton.onClick.AddListener(() => manager.SetPaused(false));
            pauseRestartButton.onClick.AddListener(() => manager.RestartBattle());
            if (pauseForfeitButton != null) pauseForfeitButton.onClick.AddListener(() => manager.Forfeit());
            closeInfoButton.onClick.AddListener(CloseInfo);
            nextButton.onClick.AddListener(() => manager.NextBattle());
            restartButton.onClick.AddListener(() => manager.RestartBattle());
            if (partyButtons != null)
            {
                for (int i = 0; i < partyButtons.Length; i++)
                {
                    int index = i;
                    partyButtons[i].onClick.AddListener(() => ToggleParty(index));
                }
            }
            if (partyStart != null)
                partyStart.onClick.AddListener(() => manager.ChooseParty(chosenParty.ToArray()));
        }

        private void OnEnable()
        {
            if (manager == null || layoutRoot == null) return;
            manager.StateChanged += Refresh;
            manager.SkillAnimationStarted += OnSkillAnimationStarted;
            manager.ActionInteractionChanged += OnActionInteractionChanged;
            manager.ExactSkillFrameChanged += OnExactSkillFrameChanged;
            manager.ExactSkillAnimationEnded += OnExactSkillAnimationEnded;
            manager.PortalTeleported += OnPortalTeleported;
            manager.PortalFrameChanged += OnPortalFrameChanged;
            manager.PortalAnimationEnded += OnPortalAnimationEnded;
            manager.SkillTravelStarted += OnSkillTravelStarted;
            manager.SkillTravelReturned += OnSkillTravelReturned;
            manager.SkillTravelArrived += OnSkillTravelArrived;
            manager.SkillTravelCompleted += OnSkillTravelCompleted;
            manager.SkillTimelineUpdated += OnSkillTimelineUpdated;
            manager.SkillTimelineEnded += ClearTimelineEffects;
            manager.FeedbackProduced += OnFeedback;
            Refresh();
        }

        private void OnDisable()
        {
            if (manager != null)
            {
                manager.StateChanged -= Refresh;
                manager.SkillAnimationStarted -= OnSkillAnimationStarted;
                manager.ActionInteractionChanged -= OnActionInteractionChanged;
                manager.ExactSkillFrameChanged -= OnExactSkillFrameChanged;
                manager.ExactSkillAnimationEnded -= OnExactSkillAnimationEnded;
                manager.PortalTeleported -= OnPortalTeleported;
                manager.PortalFrameChanged -= OnPortalFrameChanged;
                manager.PortalAnimationEnded -= OnPortalAnimationEnded;
                manager.SkillTravelStarted -= OnSkillTravelStarted;
                manager.SkillTravelReturned -= OnSkillTravelReturned;
                manager.SkillTravelArrived -= OnSkillTravelArrived;
                manager.SkillTravelCompleted -= OnSkillTravelCompleted;
                manager.SkillTimelineUpdated -= OnSkillTimelineUpdated;
                manager.SkillTimelineEnded -= ClearTimelineEffects;
                manager.FeedbackProduced -= OnFeedback;
            }
            ClearDrag();
            HideTooltip(null);
            HideStatusTooltip();
            ClearEffects();
        }

        private void OnDestroy()
        {
            if (ownsFont && runtimeFont != null)
                Destroy(runtimeFont);
            impactFrames?.Dispose();
        }

        private void Refresh()
        {
            if (manager == null || layoutRoot == null) return;

            if (previousHand != manager.Hand)
            {
                previousHand = manager.Hand;
                ClearEffects();
                HideStatusTooltip();
                CloseInfo();
                ClearDrag();
                HideTooltip(null);
                for (int i = popupLayer.childCount - 1; i >= 0; i--)
                {
                    var child = popupLayer.GetChild(i).gameObject;
                    child.SetActive(false);
                    Destroy(child);
                }
            }

            bool ready = manager.Hand != null && manager.Turns != null;
            turnLabel.text = !ready ? BattleLoadout.ShownFloor(manager.Floor) + "층 · 전투 준비" : BattleLoadout.ShownFloor(manager.Floor) + "층 · " + manager.Turns.TurnNumber + "턴 · "
                + (manager.Phase == BattlePhase.Enemy ? "적군" : manager.HasEnded ? "종료" : "아군");
            messageLabel.text = manager.Message;
            actionLabel.text = ready
                ? "행동횟수  " + manager.Turns.ActionsRemaining + " / " + manager.Turns.ActionLimit
                : "행동횟수  -";
            actionLabel.color = ready && manager.Turns.ActionsRemaining == 0 ? UiFactory.Red : UiFactory.Cyan;
            gaugeView.Bind(manager.Gauge);

            for (int i = 0; i < allyViews.Length; i++)
            {
                CharacterUnit unit = i < manager.Allies.Count ? manager.Allies[i] : null;
                allyViews[i].Bind(this, unit, manager.IsSelectableCharacter(unit));
            }

            for (int i = 0; i < enemyViews.Length; i++)
            {
                CharacterUnit unit = i < manager.Enemies.Count ? manager.Enemies[i] : null;
                enemyViews[i].Bind(this, unit, manager.IsSelectableCharacter(unit));
            }

            int count = ready ? manager.Hand.Count : 0;
            handLabel.text = "손패 " + count + " / " + BattleSettings.MaxHandSize;
            // 손패는 오른쪽 아래에 고정하고, 장수에 따라 크기를 줄입니다.
            // 왼쪽부터 오른쪽으로 채우고 카드 하단을 맞춥니다.
            float handScale = GetHandCardScale(count);
            float cardWidth = CardView.Width * handScale;
            float cardTop = handArea.rect.height - CardView.Height * handScale - 3f;

            for (int i = 0; i < handViews.Length; i++)
            {
                if (i >= count)
                {
                    handViews[i].gameObject.SetActive(false);
                    continue;
                }

                CardInstance card = manager.Hand.Cards[i];
                UiFactory.Place(handViews[i].Rect, i * (cardWidth + HandGap),
                    cardTop, CardView.Width, CardView.Height);
                handViews[i].Rect.localScale = Vector3.one * handScale;
                handViews[i].BindHand(this, card, manager.SelectedCard == card);
            }

            if (ready) QueueMergeAnimations(manager.Hand.ConsumeMergeEvents());
            ApplyMergeVisibility();

            for (int i = 0; i < slotViews.Length; i++)
                slotViews[i].Bind(this, i, ready ? manager.Turns.GetSlot(i) : null);

            endTurnButton.interactable = manager.CanEndTurn && !mergeBusy;
            ultimateButton.interactable = manager.CanUseUltimate && !mergeBusy;
            cancelButton.interactable = manager.CanInteract && !mergeBusy && manager.Selection != SelectionMode.None;
            pauseButton.interactable = ready && !manager.HasEnded && !manager.IsPaused;

            if (!manager.CanInteract)
            {
                CloseInfo();
                HideTooltip(null);
                ClearDrag();
            }
            else if (infoUnit != null && infoPanel.activeSelf)
            {
                UpdateInfoHealth();
            }

            if (manager.IsPaused || manager.HasEnded) HideStatusTooltip();
            pausePanel.SetActive(manager.IsPaused);
            resultPanel.SetActive(manager.HasEnded);
            RefreshPartyPicker();

            if (manager.HasEnded)
            {
                bool win = manager.Phase == BattlePhase.Victory;
                resultTitle.text = win ? "승리!" : "패배...";
                resultTitle.color = win ? UiFactory.Green : UiFactory.Red;
                resultMessage.text = manager.IsReturningToMap ? "맵으로 돌아가는 중..."
                    : win ? "아군의 남은 체력을 유지하고 다음 전투로 이동합니다."
                    : "다시 시작하면 아군 체력이 전부 회복됩니다.";

                nextButton.gameObject.SetActive(win && !manager.IsReturningToMap);
                restartButton.gameObject.SetActive(!win && !manager.IsReturningToMap);
            }
        }

        public void OnHandClicked(CardInstance card)
        {
            if (manager == null || infoPanel.activeSelf || mergeBusy) return;
            manager.ClickCard(card);
        }

        public void OnSlotClicked(int index)
        {
            if (manager == null || !manager.CanInteract || infoPanel.activeSelf || mergeBusy
                || manager.Turns == null || manager.Hand == null) return;
            var pending = new List<ReturnMotion>();
            var previous = new List<QueuedAction>();
            // 취소 전에 중앙 카드들의 실제 시작 좌표를 기록합니다.
            for (int i = 0; i < slotViews.Length; i++)
            {
                var action = manager.Turns.GetSlot(i);
                if (action == null || action.IsRecord || action.Card == null) continue;
                RectTransform slotRect = (RectTransform)slotViews[i].transform;
                Vector3 world = slotRect.TransformPoint(new Vector3(SlotView.Width / 2f,
                    -SlotView.Height / 2f, 0f));
                pending.Add(new ReturnMotion
                {
                    Card = action.Card, Origin = mergeLayer.InverseTransformPoint(world),
                    OriginScale = slotRect.lossyScale.x / Mathf.Max(0.001f, mergeLayer.lossyScale.x)
                });
                previous.Add(action);
            }

            // 상태 갱신 때 버튼이 잠깐 활성화되지 않게 먼저 입력을 잠급니다.
            mergeBusy = true;
            if (!manager.ReturnSlot(index))
            {
                mergeBusy = false;
                Refresh();
                return;
            }

            var animated = new List<ReturnMotion>();
            for (int i = 0; i < pending.Count; i++)
            {
                if (manager.Turns.FindSlot(previous[i]) >= 0) continue;
                ReturnMotion motion = pending[i];
                int first = -1;
                for (int h = 0; h < manager.Hand.Count; h++)
                {
                    CardInstance restored = manager.Hand.Cards[h];
                    if (manager.Hand.IsRelated(motion.Card, restored))
                    {
                        if (first < 0) first = h;
                        hiddenMergeResults.Add(restored);
                    }
                }
                if (first < 0) continue;
                motion.Destination = HandCardCenter(first, manager.Hand.Count);
                animated.Add(motion);
            }
            ApplyMergeVisibility();
            if (animated.Count == 0)
            {
                mergeBusy = false;
                Refresh();
                return;
            }
            StartCoroutine(PlayReturnMotion(animated));
        }

        private IEnumerator PlayReturnMotion(List<ReturnMotion> motions)
        {
            foreach (ReturnMotion item in motions)
            {
                item.Ghost = NewMergeGhost(item.Card);
                PlaceGhost(item.Ghost, item.Origin, item.OriginScale);
            }
            float elapsed = 0f;
            const float seconds = 0.36f;
            while (elapsed < seconds)
            {
                float t = Mathf.SmoothStep(0f, 1f, elapsed / seconds);
                foreach (ReturnMotion item in motions)
                {
                    Vector2 position = Vector2.Lerp(item.Origin, item.Destination, t);
                    position.y += Mathf.Sin(t * Mathf.PI) * 54f;
                    PlaceGhost(item.Ghost, position,
                        Mathf.Lerp(item.OriginScale, GetHandCardScale(manager.Hand.Count), t));
                }
                yield return null;
                elapsed += Time.deltaTime;
            }
            foreach (ReturnMotion item in motions)
                if (item.Ghost != null)
                {
                    item.Ghost.gameObject.SetActive(false);
                    Destroy(item.Ghost.gameObject);
                }
            hiddenMergeResults.Clear();
            ApplyMergeVisibility();
            mergeBusy = false;
            Refresh();
        }

        public void OnCharacterClicked(CharacterUnit unit)
        {
            if (manager == null || unit == null || infoPanel.activeSelf || mergeBusy) return;

            bool handled = manager.ClickCharacter(unit);
            if (!handled && unit.IsAlly)
                OpenInfo(unit);
        }

        private void OpenInfo(CharacterUnit unit)
        {
            if (!manager.CanInteract) return;
            infoUnit = unit;
            infoName.text = unit.DisplayName;
            infoPortrait.sprite = unit.Data.portraitSprite != null
                ? unit.Data.portraitSprite : unit.Data.battleSprite;
            infoPortrait.color = infoPortrait.sprite == null ? (Color)UiFactory.Edge : Color.white;
            UpdateInfoHealth();

            infoPanel.SetActive(true);
            for (int i = 0; i < infoCards.Length; i++)
                infoCards[i].BindPreview(this, unit.Data, unit.Data.GetSkill(i + 1), i + 1);
        }

        private void UpdateInfoHealth()
        {
            if (infoUnit == null) return;
            infoHealth.text = infoUnit.Data.role + "\n체력 " + infoUnit.CurrentHealth
                + " / " + infoUnit.MaxHealth + "\n방어막 " + infoUnit.Shield;
            // 캐릭터 정보창 아래쪽 안내 칸에 아이템·능력치 중첩 과정(맵에서 넘어온 경우)
            var help = infoPanel != null ? infoPanel.transform.Find("Window/InfoHelp") : null;
            var helpText = help != null ? help.GetComponent<Text>() : null;
            if (helpText != null)
            {
                UiFactory.Place(helpText.rectTransform, 270, 405, 795, 320);
                helpText.supportRichText = true;
                helpText.resizeTextForBestFit = true;
                helpText.resizeTextMinSize = 14;
                helpText.resizeTextMaxSize = 23;
                helpText.text = (BattleLoadout.Current != null ? BattleLoadout.Current.DescribeUnit(infoUnit) + "\n" : "")
                    + "스킬 카드를 0.5초 이상 누르면 피해 계산 과정을 볼 수 있습니다.";
            }
        }

        private void CloseInfo()
        {
            infoUnit = null;
            if (infoPanel != null) infoPanel.SetActive(false);
            HideTooltip(null);
        }

        public void ShowTooltip(CardView view)
        {
            if (!CanInspect || view == null || view.Skill == null) return;
            tooltipOwner = view;
            tooltipText.text = view.Skill.GetTooltipText();
            // 맵에서 가져온 아이템·능력치 보정(피해 수치와 발동 효과)
            if (BattleLoadout.Current != null)
                foreach (var unit in manager.Allies)
                    if (unit.Data == view.Character) { tooltipText.text = tooltipText.text.TrimEnd() + BattleLoadout.Current.DescribeCard(unit, view.Skill); break; }
            if (tooltipPreview != null) tooltipPreview.Bind(view.Character, view.Skill);

            float width = tooltipPreview != null ? 930f : 530f;
            float height = tooltipPreview != null ? 356f : 267f;
            Vector3 local = layoutRoot.InverseTransformPoint(view.Rect.position);
            float x = Mathf.Clamp(local.x, 15f, 1920f - width - 15f);
            float cardTop = -local.y;
            float below = cardTop + CardView.Height * view.Rect.lossyScale.y / layoutRoot.lossyScale.y + 10f;
            float y = cardTop >= height + 12f ? cardTop - height - 10f
                : Mathf.Min(1080f - height - 12f, below);
            UiFactory.Place(tooltipPanel, x, y, width, height);
            tooltipPanel.SetAsLastSibling();
            tooltipPanel.gameObject.SetActive(true);
        }

        public void HideTooltip(CardView view)
        {
            if (tooltipPanel == null || (view != null && tooltipOwner != view)) return;
            tooltipOwner = null;
            tooltipPanel.gameObject.SetActive(false);
        }

        public bool BeginCardDrag(CardView source, Vector2 screenPoint)
        {
            if (source == null || source.Mode != CardViewMode.Hand || source.Card == null
                || !manager.CanInteract
                || (manager.Turns.ActionsRemaining <= 0 && !(BattleLoadout.Current != null && BattleLoadout.Current.IsAwakened(source.Card.Owner)))
                || infoPanel.activeSelf || mergeBusy)
                return false;

            ClearDrag();
            HideTooltip(null);
            HideStatusTooltip();
            dragOrigin = source;
            source.SetVisualAlpha(0.18f);
            // 카드의 잡은 지점을 유지한 채 마우스 위치를 따라갑니다.
            Vector2 sourceCenter = (Vector2)layoutRoot.InverseTransformPoint(
                source.Rect.TransformPoint(new Vector3(CardView.Width * 0.5f, -CardView.Height * 0.5f, 0f)));
            dragCenterOffset = Vector2.zero;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(layoutRoot, screenPoint, null,
                out Vector2 localPointer))
                dragCenterOffset = sourceCenter - localPointer;
            dragGhost = cardTemplate == null ? CardView.Create(layoutRoot, runtimeFont)
                : Instantiate(cardTemplate, layoutRoot, false);
            BattleFontUtility.Apply(dragGhost.transform, runtimeFont);
            dragGhost.BindGhost(source.Card);
            dragGhost.transform.SetAsLastSibling();
            UpdateCardDrag(screenPoint);
            return true;
        }

        public void UpdateCardDrag(Vector2 screenPoint)
        {
            if (dragGhost == null) return;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                layoutRoot, screenPoint, null, out Vector2 local))
            {
                float scale = dragOrigin == null ? 1f : dragOrigin.Rect.localScale.x;
                PlaceGhost(dragGhost, local + dragCenterOffset, scale);
            }
        }

        public void EndCardDrag(CardView source, Vector2 screenPoint)
        {
            if (dragOrigin != source) return;
            CardInstance card = source.Card;
            bool inside = RectTransformUtility.RectangleContainsScreenPoint(handArea, screenPoint, null);
            int targetIndex = -1;

            if (inside && manager.CanInteract && manager.Hand != null && manager.Hand.Count > 0
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    handArea, screenPoint, null, out Vector2 local))
            {
                int count = manager.Hand.Count;
                float cardWidth = CardView.Width * GetHandCardScale(count);
                targetIndex = Mathf.Clamp(Mathf.RoundToInt((local.x -
                    cardWidth * 0.5f) / (cardWidth + HandGap)), 0, count - 1);
            }

            ClearDrag();
            if (targetIndex >= 0)
                manager.MoveCard(card, targetIndex);
        }

        public void CancelCardDrag(CardView source)
        {
            if (source == dragOrigin) ClearDrag();
        }

        private void ClearDrag()
        {
            if (dragOrigin != null) dragOrigin.SetVisualAlpha(1f);
            dragOrigin = null;
            dragCenterOffset = Vector2.zero;
            if (dragGhost != null)
            {
                dragGhost.gameObject.SetActive(false);
                Destroy(dragGhost.gameObject);
                dragGhost = null;
            }
        }

        private static void PlaceGhost(CardView view, Vector2 center, float scale)
        {
            if (view == null) return;
            UiFactory.Place(view.Rect, center.x - CardView.Width * scale * 0.5f,
                -center.y - CardView.Height * scale * 0.5f, CardView.Width, CardView.Height);
            view.Rect.localScale = Vector3.one * scale;
        }

        private Vector2 HandCardCenter(int index, int count)
        {
            float scale = GetHandCardScale(count);
            float width = CardView.Width * scale;
            float top = handArea.rect.height - CardView.Height * scale - 3f;
            Vector3 world = handArea.TransformPoint(new Vector3(index * (width + HandGap)
                + width * 0.5f, -top - CardView.Height * scale * 0.5f, 0f));
            return (Vector2)mergeLayer.InverseTransformPoint(world);
        }

        private int FindHandIndex(CardInstance card)
        {
            if (manager.Hand == null) return -1;
            for (int i = 0; i < manager.Hand.Count; i++)
                if (manager.Hand.Cards[i] == card) return i;
            return -1;
        }

        private void ApplyMergeVisibility()
        {
            if (handViews == null) return;
            foreach (CardView view in handViews)
                if (view != null && view.gameObject.activeSelf)
                    view.SetVisualAlpha(view == dragOrigin ? 0.18f
                        : hiddenMergeResults.Contains(view.Card) ? 0f : 1f);
        }

        private void QueueMergeAnimations(List<CardMergeEvent> events)
        {
            if (mergeLayer == null || events == null || events.Count == 0) return;
            foreach (CardMergeEvent merge in events)
            {
                // 새 카드가 손패에서 먼저 보이지 않게 하고, 합성 후에 표시합니다.
                hiddenMergeResults.Add(merge.Result);
                mergeQueue.Enqueue(merge);
            }
            if (!mergeBusy)
            {
                mergeBusy = true;
                StartCoroutine(PlayMergeQueue());
            }
        }

        private CardView NewMergeGhost(CardInstance card)
        {
            CardView view = cardTemplate == null ? CardView.Create(mergeLayer, runtimeFont)
                : Instantiate(cardTemplate, mergeLayer, false);
            if (runtimeFont != null) BattleFontUtility.Apply(view.transform, runtimeFont);
            view.BindGhost(card);
            return view;
        }

        private IEnumerator PlayMergeQueue()
        {
            while (mergeQueue.Count > 0)
            {
                CardMergeEvent merge = mergeQueue.Dequeue();
                int before = merge.CountBefore;
                float initialScale = GetHandCardScale(before);
                Vector2 fromLeft = HandCardCenter(merge.LeftIndex, before);
                Vector2 fromRight = HandCardCenter(merge.LeftIndex + 1, before);
                int finalIndex = FindHandIndex(merge.Result);
                int finalCount = finalIndex >= 0 ? manager.Hand.Count : Mathf.Max(1, before - 1);
                int resultIndex = finalIndex >= 0 ? finalIndex : Mathf.Min(merge.LeftIndex, finalCount - 1);
                Vector2 center = HandCardCenter(resultIndex, finalCount);
                float finalScale = GetHandCardScale(finalCount);

                CardView left = NewMergeGhost(merge.Left);
                CardView right = NewMergeGhost(merge.Right);
                float elapsed = 0f;
                const float slideSeconds = 0.22f;
                while (elapsed < slideSeconds)
                {
                    float t = Mathf.SmoothStep(0f, 1f, elapsed / slideSeconds);
                    float scale = Mathf.Lerp(initialScale, finalScale * 0.92f, t);
                    PlaceGhost(left, Vector2.Lerp(fromLeft, center, t), scale);
                    PlaceGhost(right, Vector2.Lerp(fromRight, center, t), scale);
                    left.SetVisualAlpha(1f - 0.25f * t);
                    right.SetVisualAlpha(1f - 0.25f * t);
                    yield return null;
                    elapsed += Time.deltaTime;
                }
                left.gameObject.SetActive(false);
                right.gameObject.SetActive(false);
                Destroy(left.gameObject);
                Destroy(right.gameObject);

                CardView result = NewMergeGhost(merge.Result);
                elapsed = 0f;
                const float popSeconds = 0.24f;
                while (elapsed < popSeconds)
                {
                    float t = Mathf.Clamp01(elapsed / popSeconds);
                    float pop = 1f + Mathf.Sin(t * Mathf.PI) * 0.22f;
                    PlaceGhost(result, center, finalScale * pop);
                    yield return null;
                    elapsed += Time.deltaTime;
                }
                result.gameObject.SetActive(false);
                Destroy(result.gameObject);
                hiddenMergeResults.Remove(merge.Result);
                ApplyMergeVisibility();
            }
            mergeBusy = false;
            if (manager != null && layoutRoot != null) Refresh();
        }

        private void ResetMergeAnimations()
        {
            mergeQueue.Clear();
            hiddenMergeResults.Clear();
            mergeBusy = false;
            if (mergeLayer != null)
                for (int i = mergeLayer.childCount - 1; i >= 0; i--)
                {
                    var child = mergeLayer.GetChild(i).gameObject;
                    child.SetActive(false);
                    Destroy(child);
                }
            ApplyMergeVisibility();
        }

        private CharacterView FindCharacterView(CharacterUnit unit)
        {
            if (unit == null) return null;
            CharacterView[] views = unit.IsAlly ? allyViews : enemyViews;
            return unit.Position >= 0 && unit.Position < views.Length
                && views[unit.Position].Unit == unit ? views[unit.Position] : null;
        }

        private void ClearEffects()
        {
            StopAllCoroutines();
            ClearTimelineEffects();
            ResetMergeAnimations();
            pendingDamage.Clear();
            pendingShield.Clear();
            shakeElapsed = shakeSeconds;
            shakeStrength = 0f;
            ResetFieldMotion();
            OnActionInteractionChanged(null, null, null);
            if (effectLayer == null) return;
            for (int i = effectLayer.childCount - 1; i >= 0; i--)
            {
                var obj = effectLayer.GetChild(i).gameObject;
                obj.SetActive(false);
                Destroy(obj);
            }
        }

        private Image CreateFxImage(string name, float size, Vector3 world)
        {
            if (effectLayer == null) return null;
            Image img = UiFactory.Image(effectLayer, name, 0, 0, size, size, Color.white);
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            img.rectTransform.anchoredPosition = (Vector2)effectLayer.InverseTransformPoint(world);
            return img;
        }

        private void RemoveFx(Image image)
        {
            if (image == null) return;
            image.gameObject.SetActive(false);
            Destroy(image.gameObject);
        }

        private void ClearTimelineEffects()
        {
            RemoveFx(timelineCast);
            timelineCast = null;
            foreach (var image in timelineEffects.Values) RemoveFx(image);
            foreach (var image in timelineProjectiles.Values) RemoveFx(image);
            timelineEffects.Clear();
            timelineProjectiles.Clear();
            projectileOrigins.Clear();
        }

        private void SetFxFrame(Image image, Sprite sprite, Vector3 position)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.enabled = sprite != null;
            image.rectTransform.anchoredPosition = (Vector2)effectLayer.InverseTransformPoint(position);
        }

        private void SetTargetFx(Dictionary<CharacterUnit, Image> images, CharacterUnit target,
            string name, float size, Sprite sprite, Vector3 position)
        {
            if (!images.TryGetValue(target, out Image image) || image == null)
            {
                if (sprite == null) return;
                image = CreateFxImage(name, size, position);
                if (image == null) return;
                images[target] = image;
            }
            SetFxFrame(image, sprite, position);
        }

        // 연출을 별도 코루틴으로 시작하지 않고 BattleManager가 표시하는 시간의 그림을 그대로 사용합니다.
        private void OnSkillTimelineUpdated(CharacterUnit caster, SkillData skill, CharacterUnit[] targets,
            SkillTimeline timeline, float elapsed)
        {
            if (effectLayer == null) return;
            var from = FindCharacterView(caster);
            if (from == null) return;
            Sprite casting = SkillTimeline.Sample(skill.castEffect, elapsed);
            if (timelineCast == null && casting != null)
                timelineCast = CreateFxImage("SkillCast", skill.effectSize, from.VisualCenterWorld);
            SetFxFrame(timelineCast, casting, from.VisualCenterWorld);

            Sprite impact = SkillTimeline.Sample(skill.impactEffect, elapsed - timeline.EffectStartTime);
            foreach (var target in targets)
            {
                var to = FindCharacterView(target);
                if (to == null) continue;
                Vector3 end = to.VisualCenterWorld;
                SetTargetFx(timelineEffects, target, "SkillEffect", skill.effectSize, impact, end);

                if (timeline.HasProjectile && elapsed >= timeline.LaunchTime && elapsed <= timeline.HitTime)
                {
                    if (!projectileOrigins.TryGetValue(target, out Vector3 origin))
                    {
                        origin = skill.projectileFromAbove ? end + effectLayer.TransformVector(new Vector3(0f, 520f, 0f)) : from.VisualCenterWorld;
                        projectileOrigins[target] = origin;
                    }
                    float progress = Mathf.Clamp01((elapsed - timeline.LaunchTime) / timeline.FlightDuration);
                    Vector3 position = Vector3.Lerp(origin, end, progress);
                    SetTargetFx(timelineProjectiles, target, "Projectile", skill.projectileSize,
                        skill.projectileSprite, position);
                    if (timelineProjectiles.TryGetValue(target, out Image image) && image != null)
                    {
                        Vector3 delta = effectLayer.InverseTransformPoint(end) -
                            effectLayer.InverseTransformPoint(origin);
                        image.rectTransform.localRotation = skill.projectileFromAbove ? Quaternion.identity : Quaternion.Euler(0f, 0f,
                            Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                    }
                }
                else if (timelineProjectiles.TryGetValue(target, out Image old))
                    SetFxFrame(old, null, end);
            }
        }

        private void OnActionInteractionChanged(CharacterUnit caster,
            CharacterUnit[] participants, CharacterUnit[] attacked)
        {
            bool active = caster != null;
            ApplyInteractionMarkers(allyViews, caster, participants, attacked, active);
            ApplyInteractionMarkers(enemyViews, caster, participants, attacked, active);
        }

        private static void ApplyInteractionMarkers(CharacterView[] views, CharacterUnit caster,
            CharacterUnit[] participants, CharacterUnit[] attacked, bool active)
        {
            if (views == null) return;
            foreach (var view in views)
            {
                if (view == null) continue;
                bool participating = active && view.Unit != null && (view.Unit == caster ||
                    (participants != null && System.Array.IndexOf(participants, view.Unit) >= 0));
                bool targeted = active && view.Unit != null && attacked != null &&
                    System.Array.IndexOf(attacked, view.Unit) >= 0;
                view.SetInteractionState(active, participating, targeted);
            }
        }

        private void ResetFieldMotion()
        {
            if (fieldRoot != null)
            {
                fieldRoot.anchoredPosition = Vector2.zero;
                fieldRoot.localScale = Vector3.one;
            }
        }

        private void OnExactSkillFrameChanged(CharacterUnit unit, SkillData skill, int index)
        {
            FindCharacterView(unit)?.SetExactSkillFrame(skill, index);
        }

        private void OnExactSkillAnimationEnded(CharacterUnit unit)
        {
            FindCharacterView(unit)?.EndExactSkillPose();
        }

        private void OnPortalFrameChanged(CharacterUnit unit, SkillData skill, int index)
        {
            FindCharacterView(unit)?.SetPortalFrame(skill, index);
        }

        private void OnPortalTeleported(CharacterUnit unit, CharacterUnit target, SkillData skill)
        {
            var view = FindCharacterView(unit);
            if (view == null) return;
            if (target == null) view.SnapHome();
            else
            {
                var destination = FindCharacterView(target);
                if (destination != null) view.SnapToTarget(destination, skill.stopDistance);
            }
        }

        private void OnPortalAnimationEnded(CharacterUnit unit)
        {
            FindCharacterView(unit)?.EndPortalPose();
        }

        private void OnSkillTravelStarted(CharacterUnit unit, CharacterUnit target, SkillData skill)
        {
            CharacterView from = FindCharacterView(unit);
            CharacterView to = FindCharacterView(target);
            if (from != null && to != null) from.TravelTo(to, skill.moveSeconds, skill.stopDistance);
        }

        private void OnSkillTravelReturned(CharacterUnit unit, SkillData skill)
        {
            FindCharacterView(unit)?.ReturnFromTravel(skill.moveSeconds);
        }

        private void OnSkillTravelArrived(CharacterUnit unit, CharacterUnit target, SkillData skill)
        {
            var from = FindCharacterView(unit);
            var to = FindCharacterView(target);
            if (from != null && to != null) from.SnapToTarget(to, skill.stopDistance);
        }

        private void OnSkillTravelCompleted(CharacterUnit unit)
        {
            FindCharacterView(unit)?.SnapHome();
        }

        private void OnSkillAnimationStarted(CharacterUnit unit, SkillData skill)
        {
            ClearTimelineEffects();
            FindCharacterView(unit)?.PlaySkill(skill);
        }

        private void OnFeedback(CombatFeedback feedback)
        {
            var view = FindCharacterView(feedback.Target);
            if (view == null) return;
            bool damaging = feedback.Kind == FeedbackKind.Damage || feedback.Kind == FeedbackKind.DamageOverTime
                || feedback.Kind == FeedbackKind.ShieldAbsorb;
            if (damaging)
            {
                // 방어막과 HP를 동시에 맞혔을 때 한 숫자/한 타격 연출로 합칩니다.
                bool absorbed = feedback.Kind == FeedbackKind.ShieldAbsorb;
                var bucket = absorbed ? pendingShield : pendingDamage;
                if (!pendingDamage.ContainsKey(feedback.Target) && !pendingShield.ContainsKey(feedback.Target))
                {
                    view.PlayHit();
                    StartCoroutine(PlayPixelImpact(view.VisualCenterWorld));
                    shakeElapsed = 0f;
                    shakeStrength = Mathf.Max(shakeStrength, shakePixels);
                }
                bucket.TryGetValue(feedback.Target, out int previous);
                bucket[feedback.Target] = previous + feedback.Amount;
                return;
            }
            SpawnFeedbackPopup(view, feedback, false);
        }

        private IEnumerator PlayPixelImpact(Vector3 world)
        {
            if (effectLayer == null) yield break;
            if (impactFrames == null) impactFrames = new PixelImpactFrames();
            var img = CreateFxImage("PixelHitBurst", 160f, world);
            if (img == null) yield break;
            float elapsed = 0f;
            float duration = PixelImpactFrames.Count * PixelImpactFrames.FrameSeconds;
            while (img != null && elapsed < duration)
            {
                img.sprite = impactFrames.Get(Mathf.FloorToInt(elapsed / PixelImpactFrames.FrameSeconds));
                yield return null;
                elapsed += PresentationDeltaTime;
            }
            if (img != null) Destroy(img.gameObject);
        }

        private void SpawnFeedbackPopup(CharacterView view, CombatFeedback feedback, bool damage)
        {
            if (runtimeFont == null || popupLayer == null) return;
            Vector3 world = view.DamageNumberWorld;
            Vector3 point = popupLayer.InverseTransformPoint(world);
            // 공격 숫자의 아래쪽이 체력바 위에 위치하도록 배치합니다.
            float x = Mathf.Clamp(point.x - 105f, 0f, 1710f);
            float y = Mathf.Clamp(point.y + (damage ? 70f : 110f), -1010f, -65f);
            DamagePopup.Spawn(popupLayer, runtimeFont, new Vector2(x, y), feedback, this, view);
        }

        private void LateUpdate()
        {
            if (manager == null) return;
            foreach (var hit in pendingDamage)
            {
                CharacterView view = FindCharacterView(hit.Key);
                if (view != null)
                    SpawnFeedbackPopup(view, new CombatFeedback(hit.Key, FeedbackKind.Damage, hit.Value), true);
            }
            pendingDamage.Clear();
            foreach (var hit in pendingShield)
            {
                CharacterView view = FindCharacterView(hit.Key);
                if (view != null)
                    SpawnFeedbackPopup(view, new CombatFeedback(hit.Key, FeedbackKind.ShieldAbsorb, hit.Value), false);
            }
            pendingShield.Clear();

            if (fieldRoot == null || manager.IsPaused) return;

            // 확대/이동은 하지 않고 피격 시 픽셀 단위 화면 흔들림만 유지합니다.
            Vector2 shakeOffset = Vector2.zero;
            if (shakeElapsed < shakeSeconds && shakeStrength > 0f)
            {
                float t = Mathf.Clamp01(shakeElapsed / Mathf.Max(0.05f, shakeSeconds));
                float amplitude = shakeStrength * (1f - t) * (1f - t);
                shakeOffset = new Vector2(Mathf.Cos(t * 7f * Mathf.PI) * amplitude,
                    Mathf.Sin(t * 5f * Mathf.PI) * amplitude * 0.42f);
                shakeElapsed += Time.unscaledDeltaTime;
            }
            else shakeStrength = 0f;

            fieldRoot.localScale = Vector3.one;
            Vector2 offset = shakeOffset;
            Vector3 scale = layoutRoot.lossyScale;
            float sx = Mathf.Max(0.001f, Mathf.Abs(scale.x));
            float sy = Mathf.Max(0.001f, Mathf.Abs(scale.y));
            fieldRoot.anchoredPosition = new Vector2(Mathf.Round(offset.x * sx) / sx,
                Mathf.Round(offset.y * sy) / sy);
        }
    }
}
