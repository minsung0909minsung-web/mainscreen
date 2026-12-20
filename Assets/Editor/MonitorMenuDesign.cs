using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using L = MainMenuLayoutBuilder;

// 메인 화면 디자인: 어두운 금속 방 + 왼쪽의 낡은 CRT 모니터(메뉴) + 오른쪽 철문(게임 시작).
//  - 모니터 화면: 맵 / 게임 시작 / 캐릭터 / 도감 / 설정. 흐린 초록 형광 화면 + 스캔라인 + 가장자리 어둠 + 지나가는 밝은 띠
//    (설정창처럼 쨍한 파랑이 아니라 눈이 편한 낮은 밝기)
//  - 모니터 오른쪽 아래 빨간 전원 버튼 = 나가기
//  - 오른쪽 철문 = 게임 시작 (문 위 표지판에 게임 로고)
// 좌표는 1920x1080 기준, 위가 0. Tools > Main Menu > Install Monitor Room Design 으로 MainMenuUI.prefab의 SketchLayout만 다시 만든다.
public static class MonitorMenuDesign
{
    // 모니터 화면(유리) 네 꼭짓점: 왼쪽 위, 오른쪽 위, 오른쪽 아래, 왼쪽 아래
    private static readonly Vector2 S_TL = new Vector2(286, 214), S_TR = new Vector2(1042, 314), S_BR = new Vector2(1060, 872), S_BL = new Vector2(276, 884);
    // 모니터 앞면(테두리) 네 꼭짓점
    private static readonly Vector2 C_TL = new Vector2(238, 72), C_TR = new Vector2(1112, 196), C_BR = new Vector2(1128, 962), C_BL = new Vector2(204, 1032);

    private static readonly Color Ink = new Color(.05f, .19f, .11f);          // 화면 글자/선(진한 초록)
    private static readonly Color WallTint = new Color(.36f, .34f, .34f);
    private static readonly Color CasingTint = new Color(.78f, .62f, .58f);
    private const float CornerX = 1196; // 왼쪽 벽과 오른쪽 벽이 만나는 모서리

    [MenuItem("Tools/Main Menu/Install Monitor Room Design")]
    public static void Install()
    {
        var root = PrefabUtility.LoadPrefabContents(L.PrefabPath);
        try
        {
            var menu = root.GetComponent<MainMenuScreen>();
            var design = root.transform.Find("SketchLayout");
            if (design == null) throw new System.InvalidOperationException("SketchLayout not found in MainMenuUI.prefab");
            Build(design, menu);
            var bg = root.transform.Find("Background")?.GetComponent<Image>();
            if (bg != null) bg.color = new Color(.025f, .024f, .024f);
            PrefabUtility.SaveAsPrefabAsset(root, L.PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        RelinkSettingsButton();
        Debug.Log("MONITOR_ROOM_INSTALLED");
    }

    // SketchLayout 안을 비우고 새로 만든다. 버튼 참조는 menu에 다시 넣는다.
    internal static void Build(Transform design, MainMenuScreen menu)
    {
        for (int i = design.childCount - 1; i >= 0; i--) Object.DestroyImmediate(design.GetChild(i).gameObject);

        if (TerminalRoomDesign.TryBuild(design, menu)) return;
        menu.doorOpensExit = false;

        BuildRoom(design);
        menu.doorButton = BuildDoor(design);
        BuildDesk(design);
        menu.quitButton = BuildMonitor(design);
        BuildScreen(design, menu);
        BuildLamps(design);
        // 방 전체 가장자리 어둠(모니터 화면 글자는 그 위에 두지 않음 - BuildScreen의 FX가 따로 처리)
        var vignette = Raw(design, "RoomVignette", -40, -40, 2000, 1160, MonitorRoomArt.Vignette, new Color(1, 1, 1, .75f));
        vignette.transform.SetSiblingIndex(design.Find("MonitorScreen").GetSiblingIndex());
        // 4:3처럼 위아래가 더 보이는 화면: 가장자리 어둠을 같은 진하기로 이어 붙인다
        int at = vignette.transform.GetSiblingIndex() + 1;
        L.Image(design, "RoomVignetteTop", -40, -340, 2000, 300, new Color(0, 0, 0, .75f)).transform.SetSiblingIndex(at);
        L.Image(design, "RoomVignetteBottom", -40, 1120, 2000, 300, new Color(0, 0, 0, .75f)).transform.SetSiblingIndex(at);

        menu.additionalMenuText = null;
        menu.loadButton = null;
        EditorUtility.SetDirty(menu);
    }

    // ---------- 방 ----------
    private static void BuildRoom(Transform d)
    {
        // 4:3 화면에서도 위아래가 비지 않도록 벽은 1080보다 위아래로 넉넉하게
        var left = Raw(d, "LeftWall", 0, -300, CornerX, 1680, MonitorRoomArt.Metal, WallTint * new Color(1, .93f, .92f, 1));
        left.uvRect = new Rect(0, 0, CornerX / 420f, 1680 / 420f);
        var right = Raw(d, "RightWall", CornerX, -300, 1920 - CornerX, 1680, MonitorRoomArt.Metal, WallTint * new Color(.9f, 1, 1, 1));
        right.uvRect = new Rect(.37f, .2f, (1920 - CornerX) / 420f, 1680 / 420f);
        // 벽판 이음새(세로 홈) + 리벳
        foreach (float x in new[] { 420f, 820f })
        {
            L.Image(d, "WallSeam", x, -300, 4, 1680, new Color(0, 0, 0, .55f));
            L.Image(d, "WallSeamLight", x + 4, -300, 2, 1680, new Color(1, 1, 1, .05f));
            for (float y = 60; y < 1080; y += 140) Rivet(d, x - 14, y, 12, .7f);
        }
        L.Image(d, "WallBand", 0, 172, CornerX, 6, new Color(0, 0, 0, .4f));
        // 모서리 세로 파이프
        Raw(d, "CornerPipe", CornerX - 22, -300, 44, 1680, MonitorRoomArt.CylinderV, new Color(.42f, .38f, .38f));
        for (float y = 140; y < 1080; y += 300) Raw(d, "PipeClamp", CornerX - 28, y, 56, 18, MonitorRoomArt.CylinderH, new Color(.32f, .29f, .28f));
        // 천장 파이프
        Raw(d, "CeilingPipe1", 0, 14, CornerX, 34, MonitorRoomArt.CylinderH, new Color(.36f, .31f, .30f));
        Raw(d, "CeilingPipe2", 0, 58, 520, 22, MonitorRoomArt.CylinderH, new Color(.3f, .27f, .26f));
        Raw(d, "CeilingPipe3", 700, 104, CornerX - 700, 22, MonitorRoomArt.CylinderH, new Color(.3f, .27f, .26f));
        Raw(d, "CeilingPipe4", CornerX, 22, 1920 - CornerX, 30, MonitorRoomArt.CylinderH, new Color(.3f, .34f, .34f));
        Raw(d, "CeilingPipe5", CornerX, 140, 110, 22, MonitorRoomArt.CylinderH, new Color(.28f, .3f, .3f));
        foreach (float x in new[] { 160f, 600f, 980f }) Raw(d, "PipeBracket", x, 8, 14, 48, MonitorRoomArt.CylinderV, new Color(.25f, .22f, .21f));
        // 벽에 번진 얼룩
        var stains = RuinedLabArt.Stains;
        Stain(d, stains[3], 900, 260, 520, .55f);
        Stain(d, stains[4], 1500, 980, 900, .5f);
        Stain(d, stains[0], 120, 900, 520, .45f);
    }

    // ---------- 문 (누르면 게임 시작) ----------
    private static Button BuildDoor(Transform d)
    {
        // 문틀(녹슨 금속) + 그림자
        var frameShadow = L.Image(d, "DoorFrameShadow", 1272, 196, 660, 900, new Color(0, 0, 0, .45f));
        var frame = Raw(d, "DoorFrame", 1290, 200, 640, 880, MonitorRoomArt.Rust, new Color(.42f, .38f, .38f));
        frame.uvRect = new Rect(.1f, .3f, 640 / 380f, 880 / 380f);
        L.Image(d, "DoorFrameEdge", 1290, 200, 640, 4, new Color(1, 1, 1, .08f));
        for (float y = 236; y < 1080; y += 120) { Rivet(d, 1306, y, 14, .8f); Rivet(d, 1896, y, 14, .8f); }

        // 문짝: 위 두 모서리가 깎인 철판. 이 모양 전체가 버튼(문을 누르면 게임 시작)
        var panelPts = new[] { new Vector2(1392, 258), new Vector2(1840, 258), new Vector2(1880, 298), new Vector2(1880, 1080), new Vector2(1350, 1080), new Vector2(1350, 300) };
        L.Poly(d, "DoorRecess", Offset(panelPts, -10, -6), new Color(0, 0, 0, .7f));
        var door = L.Poly(d, "DoorButton", panelPts, new Color(.40f, .44f, .45f));
        door.texture = MonitorRoomArt.Metal; door.uvRect = new Rect(.4f, .1f, 1.35f, 2f);
        var button = Attach(door, new Color(.84f, .84f, .84f), Color.white, new Color(.66f, .7f, .7f));
        var t = door.transform;
        // 안쪽 돋을판
        var inner = L.Poly(t, "InnerPlate", Local(door, new[] { new Vector2(1420, 300), new Vector2(1812, 300), new Vector2(1840, 328), new Vector2(1840, 1060), new Vector2(1390, 1060), new Vector2(1390, 330) }), new Color(.36f, .40f, .41f));
        inner.texture = MonitorRoomArt.Metal; inner.uvRect = new Rect(.8f, .5f, 1.2f, 1.9f);
        Outline(inner, "InnerPlateEdge", new Color(0, 0, 0, .55f), 3);
        foreach (var p in new[] { new Vector2(1410, 345), new Vector2(1822, 345), new Vector2(1410, 1040), new Vector2(1822, 1040), new Vector2(1410, 690), new Vector2(1822, 690) })
            Rivet(t, p.x - 1350, p.y - 258, 14, .9f);
        // 경첩
        foreach (float y in new[] { 360f, 820f })
        {
            Raw(t, "Hinge", 1868 - 1350, y - 258, 30, 110, MonitorRoomArt.CylinderV, new Color(.33f, .33f, .33f));
            Rivet(t, 1874 - 1350, y - 258 + 12, 12, .8f); Rivet(t, 1874 - 1350, y - 258 + 86, 12, .8f);
        }
        // 표지판 + 게임 로고 (로고는 메인 화면 검증용으로 SketchLayout 바로 아래 WallLogo 이름을 쓴다)
        var plate = Raw(t, "SignPlate", 1458 - 1350, 392 - 258, 318, 212, MonitorRoomArt.Rust, new Color(.22f, .2f, .2f));
        plate.uvRect = new Rect(.2f, .6f, .8f, .55f);
        L.Image(plate.transform, "SignInner", 12, 12, 294, 188, new Color(.03f, .035f, .04f, .92f));
        foreach (var p in new[] { new Vector2(3, 3), new Vector2(301, 3), new Vector2(3, 195), new Vector2(301, 195) }) Rivet(plate.transform, p.x, p.y, 14, .9f);
        // 빨간 버튼 상자 + 손잡이 + 안내판
        L.Image(t, "ButtonBoxShadow", 1384 - 1350 + 4, 662 - 258 + 5, 76, 76, new Color(0, 0, 0, .5f));
        var box = Raw(t, "ButtonBox", 1384 - 1350, 662 - 258, 76, 76, MonitorRoomArt.Metal, new Color(.3f, .3f, .3f));
        box.uvRect = new Rect(0, 0, .2f, .2f);
        L.Image(box.transform, "RedLight", 18, 18, 40, 40, new Color(.9f, .1f, .08f));
        L.Image(box.transform, "RedLightShine", 22, 21, 16, 8, new Color(1, .7f, .65f, .55f));
        var redGlow = Raw(t, "RedLightGlow", 1384 - 1350 - 40, 662 - 258 - 40, 156, 156, MonitorRoomArt.Glow, new Color(1, .15f, .1f, .45f));
        redGlow.gameObject.AddComponent<MenuFlicker>().depth = .3f;
        Raw(t, "HandleBase", 1496 - 1350, 700 - 258, 46, 46, MonitorRoomArt.Rivet, new Color(.9f, .9f, .92f));
        Raw(t, "Handle", 1520 - 1350, 712 - 258, 128, 22, MonitorRoomArt.CylinderH, new Color(.55f, .55f, .57f));
        Raw(t, "HandleTip", 1636 - 1350, 708 - 258, 26, 30, MonitorRoomArt.Rivet, new Color(.85f, .85f, .87f));
        var sign = L.Poly(t, "StartPlate", Local(door, new[] { new Vector2(1384, 760), new Vector2(1500, 760), new Vector2(1500, 806), new Vector2(1384, 806) }), new Color(.16f, .17f, .17f));
        var signEdge = L.Poly(sign.transform, "Edge", new[] { new Vector2(0, 0), new Vector2(116, 0), new Vector2(116, 46), new Vector2(0, 46) }, new Color(.5f, .5f, .5f, .6f)); signEdge.outlineWidth = 2;
        L.Stretch(signEdge.rectTransform);
        var signText = L.Label(sign.transform, "Label", "게임 시작", 22, new Color(.72f, .72f, .7f));
        ((RectTransform)signText.transform).offsetMin = ((RectTransform)signText.transform).offsetMax = Vector2.zero;
        // 문 아래 틈으로 새는 빛
        L.Image(t, "DoorGap", 0, 1080 - 258 - 6, 530, 6, new Color(.55f, .9f, .85f, .12f));

        // 표지판 위 게임 로고
        AddLogo(d, new Rect(1478, 410, 278, 176));
        return button;
    }

    private static void AddLogo(Transform d, Rect area)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(L.LogoPath);
        var uv = L.LogoContentUV(L.LogoPath);
        float aspect = texture != null ? (uv.width * texture.width) / (uv.height * texture.height) : 1.4f;
        float w = area.width, h = w / aspect;
        if (h > area.height) { h = area.height; w = h * aspect; }
        float x = area.x + (area.width - w) / 2, y = area.y + (area.height - h) / 2;
        var corners = new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) };
        var glow = Raw(d, "WallLogoGlow", x - 40, y - 30, w + 80, h + 60, MonitorRoomArt.Glow, new Color(.4f, .9f, .85f, .12f));
        glow.gameObject.AddComponent<MenuFlicker>().depth = .2f;
        var logo = Perspective(d, "WallLogo", corners, texture, new Color(.95f, .93f, .97f));
        logo.uvRect = uv;
    }

    // ---------- 책상 + 키보드 ----------
    private static void BuildDesk(Transform d)
    {
        var desk = L.Poly(d, "Desk", new[] { new Vector2(0, 1000), new Vector2(1290, 930), new Vector2(1290, 1380), new Vector2(0, 1380) }, new Color(.40f, .27f, .25f));
        desk.texture = MonitorRoomArt.Rust; desk.uvRect = new Rect(0, 0, 3.2f, 1.2f);
        // 문 아래 바닥(4:3에서 보이는 부분)
        L.Image(d, "Floor", 1290, 1080, 630, 300, new Color(.05f, .05f, .05f));
        Line(d, "DeskEdge", new Vector2(0, 1000), new Vector2(1290, 930), 3, new Color(1, .7f, .6f, .12f));
        // 키보드(아래쪽에 살짝 보임)
        var kb = L.Poly(d, "Keyboard", new[] { new Vector2(470, 1034), new Vector2(1010, 1006), new Vector2(1040, 1080), new Vector2(430, 1080) }, new Color(.30f, .28f, .25f));
        for (int row = 0; row < 2; row++)
            for (int k = 0; k < 12; k++)
            {
                float u0 = .03f + k * .08f, u1 = u0 + .065f, v0 = .18f + row * .42f, v1 = v0 + .32f;
                var q = Quad(new[] { new Vector2(470, 1034), new Vector2(1010, 1006), new Vector2(1040, 1080), new Vector2(430, 1080) }, u0, v0, u1, v1);
                L.Poly(d, "Key", q, new Color(.62f, .58f, .5f));
            }
    }

    // ---------- 모니터 (빨간 전원 버튼 = 나가기) ----------
    private static Button BuildMonitor(Transform d)
    {
        // 옆판(통풍구) + 앞 테두리 + 화면 둘레 홈
        var sidePts = new[] { new Vector2(0, 230), C_TL, C_BL, new Vector2(0, 1000) };
        var side = L.Poly(d, "MonitorSide", sidePts, CasingTint * .55f);
        side.texture = MonitorRoomArt.Rust; side.uvRect = new Rect(.3f, .1f, .7f, 2.2f); side.color = new Color(side.color.r, side.color.g, side.color.b, 1);
        for (int g = 0; g < 2; g++)
            for (int i = 0; i < 8; i++)
            {
                float y = (g == 0 ? 330 : 770) + i * 17;
                Line(d, "Vent", new Vector2(40, y), new Vector2(178, y - 52), 6, new Color(0, 0, 0, .75f));
            }
        L.Poly(d, "MonitorShadow", Offset(new[] { C_TL, C_TR, C_BR, C_BL }, 18, 14), new Color(0, 0, 0, .55f));
        var face = L.Poly(d, "MonitorCasing", new[] { C_TL, C_TR, C_BR, C_BL }, CasingTint);
        face.texture = MonitorRoomArt.Rust; face.uvRect = new Rect(0, 0, 2.3f, 2f);
        var faceEdge = L.Poly(d, "MonitorCasingEdge", new[] { C_TL, C_TR, C_BR, C_BL }, new Color(1, .85f, .8f, .14f)); faceEdge.outlineWidth = 3;
        var recess = Expand(new[] { S_TL, S_TR, S_BR, S_BL }, 26);
        L.Poly(d, "ScreenRecess", recess, new Color(.05f, .04f, .04f));
        var recessEdge = L.Poly(d, "ScreenRecessEdge", recess, new Color(0, 0, 0, .8f)); recessEdge.outlineWidth = 6;
        foreach (var p in new[] { new Vector2(270, 106), new Vector2(1084, 218), new Vector2(1098, 934), new Vector2(240, 998), new Vector2(1104, 572), new Vector2(226, 560) })
            Rivet(d, p.x - 11, p.y - 11, 22, 1f);
        // 아래쪽 베이지 버튼 3개 + 빨간 전원 버튼
        for (int i = 0; i < 3; i++)
        {
            float x = 902 + i * 36, y = 912 - i * 2;
            L.Image(d, "PanelButtonShadow", x + 3, y + 4, 28, 26, new Color(0, 0, 0, .6f));
            L.Image(d, "PanelButton", x, y, 28, 26, new Color(.66f, .61f, .5f));
            L.Image(d, "PanelButtonShine", x + 3, y + 3, 22, 5, new Color(1, 1, 1, .18f));
        }
        var glow = Raw(d, "PowerGlow", 1018, 872, 100, 100, MonitorRoomArt.Glow, new Color(1, .12f, .08f, .5f));
        glow.gameObject.AddComponent<MenuFlicker>().depth = .35f;
        L.Image(d, "PowerButtonShadow", 1052 - 18 + 3, 920 - 18 + 4, 36, 34, new Color(0, 0, 0, .6f));
        var power = L.Poly(d, "QuitButton", new[] { new Vector2(1034, 903), new Vector2(1070, 901), new Vector2(1071, 935), new Vector2(1035, 937) }, new Color(.92f, .12f, .09f));
        var button = Attach(power, new Color(.82f, .82f, .82f), Color.white, new Color(.6f, .6f, .6f));
        L.Image(power.transform, "Shine", 5, 4, 20, 7, new Color(1, .75f, .7f, .55f)).raycastTarget = false;
        var label = MainMenuLayoutBuilder.Rect(d, "PowerLabel", 1020, 944, 66, 24);
        var text = label.gameObject.AddComponent<Text>(); text.text = "전원"; text.fontSize = 18; text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(.85f, .72f, .66f, .55f); text.raycastTarget = false; label.gameObject.AddComponent<MenuLabelFont>();
        return button;
    }

    // ---------- 모니터 화면 (메뉴) ----------
    private static void BuildScreen(Transform d, MainMenuScreen menu)
    {
        var quad = new[] { S_TL, S_TR, S_BR, S_BL };
        var outline = Rounded(quad, 34, 7);
        var screen = L.Poly(d, "MonitorScreen", outline, Color.white);
        screen.texture = MonitorRoomArt.Screen;

        var map = Region(d, "MapArea", .045f, .11f, .47f, .9f, new Color(.18f, .3f, .22f, .16f));
        AddImageSlot(map, "MapImage", "맵", 64);
        Outline(map, "MapBorder", Ink, 3);
        menu.startButton = ScreenButton(d, "StartGameButton", "게임 시작", .53f, .19f, .96f, .41f, 48);
        menu.charactersButton = ScreenButton(d, "CharactersButton", "캐릭터", .53f, .45f, .97f, .66f, 48);
        menu.codexButton = ScreenButton(d, "CodexButton", "도감", .53f, .7f, .74f, .9f, 44);
        menu.settingsButton = ScreenButton(d, "SettingsButton", "설정", .78f, .7f, .97f, .9f, 44);

        // 화면 효과: 둥근 화면 모양으로 잘라서 스캔라인, 가장자리 어둠, 지나가는 띠, 유리 반사를 겹친다(클릭은 통과)
        var fx = L.Poly(d, "ScreenFX", outline, Color.white);
        fx.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var ft = fx.transform;
        Vector2[] Loc(Vector2[] pts) { var r = new Vector2[pts.Length]; for (int i = 0; i < pts.Length; i++) r[i] = pts[i] - Bounds(outline).min; return r; }
        var lines = Perspective(ft, "Scanlines", Loc(quad), ScanlineTexture(), new Color(1, 1, 1, .55f));
        lines.uvRect = new Rect(0, 0, 1, (S_BL.y - S_TL.y) / 3f);
        var band = L.Poly(ft, "RollingBand", Loc(quad), new Color(.75f, 1f, .82f, .05f));
        band.gameObject.AddComponent<CrtRollingBand>().screen = (Vector2[])band.corners.Clone();
        var breath = L.Poly(ft, "Flicker", Loc(quad), new Color(.02f, .05f, .03f, .1f));
        breath.gameObject.AddComponent<MenuFlicker>().depth = .6f;
        Perspective(ft, "Vignette", Loc(quad), MonitorRoomArt.Vignette, new Color(1, 1, 1, .95f));
        Perspective(ft, "Glare", Loc(quad), MonitorRoomArt.Glare, new Color(1, 1, 1, .07f));
        foreach (var g in fx.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        fx.raycastTarget = false;
        // 화면 빛이 테두리에 살짝 번짐
        var spill = Raw(d, "ScreenSpill", 200, 150, 960, 820, MonitorRoomArt.Glow, new Color(.45f, .7f, .55f, .08f));
        spill.transform.SetSiblingIndex(d.Find("MonitorScreen").GetSiblingIndex());
    }

    private static Button ScreenButton(Transform d, string name, string title, float l, float t, float r, float b, int size)
    {
        var shape = Region(d, name, l, t, r, b, new Color(.06f, .22f, .13f, .55f));
        Outline(shape, name + "Border", Ink, 3);
        L.Label(shape.transform, "Label", title, size, Ink);
        // 평소엔 거의 투명, 마우스를 올리면 진하게(반전 느낌)
        var button = shape.gameObject.AddComponent<Button>(); button.targetGraphic = shape; shape.raycastTarget = true;
        var colors = button.colors;
        colors.normalColor = new Color(1, 1, 1, .1f); colors.highlightedColor = colors.selectedColor = new Color(1, 1, 1, .5f);
        colors.pressedColor = new Color(1, 1, 1, .85f); colors.disabledColor = new Color(1, 1, 1, .05f); colors.fadeDuration = .06f;
        button.colors = colors;
        return button;
    }

    // ---------- 조명 ----------
    private static void BuildLamps(Transform d)
    {
        // 빨간 경고등(모니터 위)
        var redWash = Raw(d, "RedLampWash", 160, -260, 920, 820, MonitorRoomArt.Glow, new Color(1, .12f, .1f, .22f));
        redWash.gameObject.AddComponent<MenuFlicker>().depth = .25f;
        redWash.transform.SetSiblingIndex(d.Find("CornerPipe").GetSiblingIndex()); // 벽에 비치는 빛은 모니터 뒤
        Raw(d, "RedLampMount", 586, 40, 52, 30, MonitorRoomArt.CylinderH, new Color(.3f, .27f, .26f));
        Ellipse(d, "RedLampGlass", 568, 62, 88, 74, new Color(.95f, .16f, .12f));
        Raw(d, "RedLampCore", 586, 76, 52, 40, MonitorRoomArt.Glow, new Color(1, .75f, .65f, .9f));
        for (int i = 0; i < 4; i++) L.Image(d, "RedLampCage", 578 + i * 22, 62, 4, 74, new Color(.12f, .08f, .07f, .9f));
        L.Image(d, "RedLampCageRing", 566, 96, 92, 5, new Color(.12f, .08f, .07f, .9f));
        var redHalo = Raw(d, "RedLampHalo", 470, -30, 284, 260, MonitorRoomArt.Glow, new Color(1, .2f, .15f, .5f));
        redHalo.gameObject.AddComponent<MenuFlicker>().depth = .3f;

        // 청록 형광등(문 위)
        var cyanWash = Raw(d, "CyanLampWash", 1240, -200, 760, 760, MonitorRoomArt.Glow, new Color(.25f, .95f, .9f, .2f));
        cyanWash.gameObject.AddComponent<MenuFlicker>().stutter = .55f;
        cyanWash.transform.SetSiblingIndex(d.Find("DoorFrameShadow").GetSiblingIndex());
        Raw(d, "CyanLampMount", 1512, 48, 230, 18, MonitorRoomArt.CylinderH, new Color(.28f, .3f, .3f));
        var tube = L.Poly(d, "CyanLampTube", Rounded(new[] { new Vector2(1500, 66), new Vector2(1754, 66), new Vector2(1754, 116), new Vector2(1500, 116) }, 18, 0), new Color(.55f, 1f, .95f));
        tube.gameObject.AddComponent<MenuFlicker>().stutter = .45f;
        for (int i = 0; i < 6; i++) L.Image(d, "CyanLampCage", 1512 + i * 44, 62, 4, 58, new Color(.08f, .12f, .12f, .85f));
        L.Image(d, "CyanLampCageBar", 1498, 88, 258, 4, new Color(.08f, .12f, .12f, .85f));
        var cyanHalo = Raw(d, "CyanLampHalo", 1430, -10, 394, 230, MonitorRoomArt.Glow, new Color(.4f, 1f, .95f, .45f));
        cyanHalo.gameObject.AddComponent<MenuFlicker>().stutter = .55f;
    }

    // ---------- 도우미 ----------
    private static Vector2 Project(float u, float v) => Vector2.Lerp(Vector2.Lerp(S_TL, S_TR, u), Vector2.Lerp(S_BL, S_BR, u), v);
    private static MenuShape Region(Transform parent, string name, float l, float t, float r, float b, Color color) =>
        L.Poly(parent, name, new[] { Project(l, t), Project(r, t), Project(r, b), Project(l, b) }, color);
    private static Vector2[] Quad(Vector2[] q, float u0, float v0, float u1, float v1)
    {
        Vector2 P(float u, float v) => Vector2.Lerp(Vector2.Lerp(q[0], q[1], u), Vector2.Lerp(q[3], q[2], u), v);
        return new[] { P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1) };
    }

    private static void Outline(MenuShape shape, string name, Color color, float width)
    {
        var rect = L.Rect(shape.transform, name, 0, 0, 0, 0); L.Stretch(rect);
        var border = rect.gameObject.AddComponent<MenuShape>(); border.corners = (Vector2[])shape.corners.Clone();
        border.color = color; border.outlineWidth = width; border.raycastTarget = false;
    }

    private static void AddImageSlot(MenuShape shape, string name, string title, int size)
    {
        shape.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var imageRect = L.Rect(shape.transform, name, 0, 0, 0, 0); L.Stretch(imageRect);
        var image = imageRect.gameObject.AddComponent<RawImage>(); image.raycastTarget = false; image.enabled = false;
        var label = L.Label(shape.transform, "Placeholder", title, size, Ink);
        var slot = shape.gameObject.AddComponent<MenuImageSlot>(); slot.image = image; slot.placeholder = label;
    }

    private static Button Attach(MenuShape shape, Color normal, Color hover, Color pressed)
    {
        shape.raycastTarget = true;
        var button = shape.gameObject.AddComponent<Button>(); button.targetGraphic = shape;
        var colors = button.colors;
        colors.normalColor = normal; colors.highlightedColor = colors.selectedColor = hover; colors.pressedColor = pressed; colors.fadeDuration = .08f;
        button.colors = colors;
        return button;
    }

    private static RawImage Raw(Transform parent, string name, float x, float y, float w, float h, Texture tex, Color color)
    {
        var rect = L.Rect(parent, name, x, y, w, h);
        var image = rect.gameObject.AddComponent<RawImage>(); image.texture = tex; image.color = color; image.raycastTarget = false;
        return image;
    }

    private static void Rivet(Transform parent, float x, float y, float size, float alpha) =>
        Raw(parent, "Rivet", x, y, size, size, MonitorRoomArt.Rivet, new Color(1, 1, 1, alpha));

    private static void Stain(Transform parent, Texture2D tex, float cx, float cy, float size, float alpha) =>
        Raw(parent, "Stain", cx - size / 2, cy - size / 2, size, size, tex, new Color(1, 1, 1, alpha));

    private static void Line(Transform parent, string name, Vector2 a, Vector2 b, float width, Color color)
    {
        var delta = b - a;
        var rect = L.Image(parent, name, a.x, a.y, delta.magnitude, width, color).rectTransform;
        rect.localEulerAngles = new Vector3(0, 0, -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
    }

    private static MenuShape Ellipse(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var shape = L.Rect(parent, name, x, y, w, h).gameObject.AddComponent<MenuShape>();
        shape.ellipse = true; shape.color = color; shape.raycastTarget = false;
        return shape;
    }

    private static PerspectiveImage Perspective(Transform parent, string name, Vector2[] pts, Texture tex, Color color)
    {
        var b = Bounds(pts);
        var rect = L.Rect(parent, name, b.xMin, b.yMin, b.width, b.height);
        var image = rect.gameObject.AddComponent<PerspectiveImage>();
        image.Texture = tex; image.color = color; image.raycastTarget = false;
        image.corners = new Vector2[4];
        for (int i = 0; i < 4; i++) image.corners[i] = new Vector2((pts[i].x - b.xMin) / b.width, 1 - (pts[i].y - b.yMin) / b.height);
        return image;
    }

    private static Rect Bounds(Vector2[] pts)
    {
        Vector2 min = pts[0], max = pts[0];
        foreach (var p in pts) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        return new Rect(min, max - min);
    }

    // parent MenuShape 안 좌표로 옮긴다(L.Poly는 부모의 왼쪽 위 기준)
    private static Vector2[] Local(MenuShape parent, Vector2[] pts)
    {
        var origin = new Vector2(parent.rectTransform.anchoredPosition.x, -parent.rectTransform.anchoredPosition.y);
        var r = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) r[i] = pts[i] - origin;
        return r;
    }

    private static Vector2[] Offset(Vector2[] pts, float dx, float dy)
    {
        var r = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) r[i] = pts[i] + new Vector2(dx, dy);
        return r;
    }

    private static Vector2[] Expand(Vector2[] pts, float amount)
    {
        Vector2 c = Vector2.zero; foreach (var p in pts) c += p; c /= pts.Length;
        var r = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++) r[i] = pts[i] + (pts[i] - c).normalized * amount;
        return r;
    }

    // 모서리가 둥글고 변이 살짝 바깥으로 부푼 사각형(CRT 유리). 볼록 다각형이라 MenuShape의 부채꼴 삼각형으로 그릴 수 있다.
    private static Vector2[] Rounded(Vector2[] q, float radius, float bow)
    {
        var pts = new List<Vector2>();
        Vector2 c = (q[0] + q[1] + q[2] + q[3]) / 4;
        for (int i = 0; i < 4; i++)
        {
            Vector2 prev = q[(i + 3) % 4], cur = q[i], next = q[(i + 1) % 4];
            Vector2 a = cur + (prev - cur).normalized * radius, b = cur + (next - cur).normalized * radius;
            for (int s = 0; s <= 6; s++) // 모서리: 2차 베지어
            {
                float t = s / 6f;
                pts.Add((1 - t) * (1 - t) * a + 2 * (1 - t) * t * cur + t * t * b);
            }
            // 변: 가운데가 bow만큼 바깥으로
            Vector2 e0 = b, e1 = next + (cur - next).normalized * radius;
            Vector2 normal = new Vector2(e1.y - e0.y, -(e1.x - e0.x)).normalized;
            if (Vector2.Dot(normal, (e0 + e1) / 2 - c) < 0) normal = -normal;
            for (int s = 1; s < 10; s++)
            {
                float t = s / 10f;
                pts.Add(Vector2.Lerp(e0, e1, t) + normal * bow * Mathf.Sin(t * Mathf.PI));
            }
        }
        return pts.ToArray();
    }

    private static Texture2D ScanlineTexture()
    {
        const string path = "Assets/GameFolder/Textures/MonitorRoom/Scanlines.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        _ = MonitorRoomArt.Glow; // 폴더 만들기
        var tex = new Texture2D(1, 3, TextureFormat.RGBA32, false) { name = "Scanlines", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        tex.SetPixels(new[] { new Color(0, .02f, .01f, .32f), new Color(0, 0, 0, 0), new Color(0, 0, 0, .08f) });
        tex.Apply();
        AssetDatabase.CreateAsset(tex, path);
        return tex;
    }

    // MainGameScene의 설정창이 새 '설정' 버튼으로 열리도록 다시 연결한다(SketchLayout을 새로 만들면 예전 버튼 참조가 끊김).
    internal static void RelinkSettingsButton()
    {
        const string scenePath = "Assets/Scenes/MainGameScene.unity";
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        SettingsMenu settings = null; MainMenuScreen main = null;
        foreach (var go in scene.GetRootGameObjects())
        {
            if (settings == null) settings = go.GetComponentInChildren<SettingsMenu>(true);
            if (main == null) main = go.GetComponentInChildren<MainMenuScreen>(true);
        }
        if (settings == null || main == null) { Debug.LogWarning("MONITOR_ROOM: settings or main menu not found in scene"); return; }
        settings.openButton = main.settingsButton;
        PrefabUtility.RecordPrefabInstancePropertyModifications(settings);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
