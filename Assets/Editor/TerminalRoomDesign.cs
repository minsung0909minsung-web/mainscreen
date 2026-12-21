using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using L = MainMenuLayoutBuilder;

internal static class TerminalRoomDesign
{
    const string Folder = "Assets/GameFolder/Textures/MonitorRoom/";
    // 문 안내판이 "게임 시작"이고 모니터 위 칸이 "SYS. ONLINE"인 그림. 문을 누르면 게임 시작.
    const string Art = Folder + "TerminalDoor.png";
    // 마우스를 올렸을 때 겹치는 '문이 살짝 열린' 부분 그림(같은 구도, 1090,140에서 582x801, 가장자리는 투명하게 번짐)
    const string OpenArt = Folder + "TerminalDoorOpen.png";
    static readonly RectInt OpenRect = new RectInt(1090, 140, 582, 801);
    // All hit polygons use the supplied artwork's top-left pixel coordinates.
    const float W = 1672, H = 941;
    static Rect UV(float x, float y, float w, float h) => new Rect(x/W, 1-(y+h)/H, w/W, h/H);

    internal static bool TryBuild(Transform design, MainMenuScreen menu)
    {
        if (!(AssetImporter.GetAtPath(Art) is TextureImporter importer)) return false;
        if (importer.npotScale != TextureImporterNPOTScale.None || importer.mipmapEnabled ||
            importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        var art = AssetDatabase.LoadAssetAtPath<Texture2D>(Art);
        Texture2D openArt = null;
        if (AssetImporter.GetAtPath(OpenArt) is TextureImporter openImporter)
        {
            if (openImporter.mipmapEnabled || openImporter.npotScale != TextureImporterNPOTScale.None || !openImporter.alphaIsTransparency)
            {
                openImporter.npotScale = TextureImporterNPOTScale.None;
                openImporter.mipmapEnabled = false;
                openImporter.textureCompression = TextureImporterCompression.Uncompressed;
                openImporter.wrapMode = TextureWrapMode.Clamp;
                openImporter.alphaIsTransparency = true;
                openImporter.SaveAndReimport();
            }
            openArt = AssetDatabase.LoadAssetAtPath<Texture2D>(OpenArt);
        }
        var focus = AssetDatabase.LoadAssetAtPath<Material>(Folder + "TerminalFocus.mat");
        if (!focus)
        {
            focus = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/GameFolder/TerminalFocus.shader"));
            AssetDatabase.CreateAsset(focus, Folder + "TerminalFocus.mat");
        }
        if (!design.GetComponent<TerminalFraming>()) design.gameObject.AddComponent<TerminalFraming>();
        var room = L.Rect(design, "TerminalRoom", 0, 0, W, H);
        room.localScale = new Vector3(1920/W,1080/H,1);
        var backdrop = room.gameObject.AddComponent<RawImage>();
        backdrop.texture = art;
        backdrop.raycastTarget = false;

        // Sign glass is illuminated independently of the steel door.
        var sign = L.Rect(room, "WallLogo", 1289, 366, 226, 139).gameObject.AddComponent<PerspectiveImage>();
        sign.Texture = art;
        sign.subdivisions = 1;
        sign.uvRect = UV(1289,366,226,139);
        sign.raycastTarget = false;
        sign.color = new Color(.6f,.94f,.92f,.24f);
        sign.gameObject.AddComponent<MenuFlicker>().depth = .8f;
        var signGroup = sign.gameObject.AddComponent<CanvasGroup>(); // 문이 열리면 닫힌 문 자리의 간판 빛은 사라진다
        signGroup.blocksRaycasts = false; signGroup.interactable = false;

        RawImage doorOpen = null;
        if (openArt)
        {
            doorOpen = L.Rect(room, "DoorOpen", OpenRect.x, OpenRect.y, OpenRect.width, OpenRect.height).gameObject.AddComponent<RawImage>();
            doorOpen.texture = openArt;
            doorOpen.color = new Color(1, 1, 1, 0);
            doorOpen.raycastTarget = false;
            doorOpen.transform.SetAsFirstSibling(); // 배경 바로 위, 등불 빛보다 아래
        }

        MenuShape Shape(string name, Color color, params Vector2[] points) => L.Poly(room, name, points, color);
        Button Control(MenuShape face, Graphic target, Color hover, Color pressed)
        {
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            var c = button.colors;
            c.normalColor = new Color(1,1,1,0);
            c.selectedColor = c.highlightedColor = hover;
            c.pressedColor = pressed;
            c.fadeDuration = .09f;
            button.colors = c;
            return button;
        }
        Button Key(string name, params Vector2[] points)
        {
            var key = Shape(name, Color.white, points);
            var r = key.rectTransform;
            key.texture = art;
            key.uvRect = UV(r.anchoredPosition.x,-r.anchoredPosition.y,r.rect.width,r.rect.height);
            key.material = focus;
            return Control(key,key,Color.white,new Color(.47f,.73f,.52f,1));
        }
        menu.charactersButton = Key("CharactersButton",new(604,450),new(887,478),new(890,560),new(604,553));
        menu.codexButton = Key("CodexButton",new(605,592),new(740,593),new(742,690),new(605,697));
        menu.settingsButton = Key("SettingsButton",new(774,593),new(891,592),new(894,680),new(775,687));

        // 맵 칸 = 지금까지 발견한 층 구조(MapAtlasScreen). 칸 위에 맵 그림을 넣을 자리(MapArea)는 그대로 두고, 누르는 곳만 겹친다.
        menu.mapButton = Key("MapButton",new(282,256),new(559,306),new(561,699),new(277,709));
        var map = Shape("MapArea",Color.white,new(282,256),new(559,306),new(561,699),new(277,709));
        map.raycastTarget = false;
        map.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var mapImage = L.Rect(map.transform,"MapImage",0,0,0,0).gameObject.AddComponent<RawImage>();
        L.Stretch(mapImage.rectTransform);
        mapImage.enabled = mapImage.raycastTarget = false;
        map.gameObject.AddComponent<MenuImageSlot>().image = mapImage;

        var band = Shape("RollingBand",new Color(.58f,1,.72f,.045f),new(252,200),new(880,330),new(910,719),new(247,769));
        band.texture = MonitorRoomArt.Glow;
        band.gameObject.AddComponent<CrtRollingBand>().screen = (Vector2[])band.corners.Clone();
        RawImage Glow(string name,float x,float y,float w,float h,Color tint)
        {
            var light = L.Rect(room,name,x-w/2,y-h/2,w,h).gameObject.AddComponent<RawImage>();
            light.texture = MonitorRoomArt.Glow;
            light.color = tint;
            light.raycastTarget = false;
            return light;
        }
        var alarm = Glow("Beacon",564,75,238,225,new Color(1,.055f,.018f,.22f)).gameObject.AddComponent<MenuFlicker>();
        alarm.depth = .94f; alarm.speed = .54f;
        var lamp = Glow("Fluorescent",1416,82,350,116,new Color(.03f,.88f,1,.17f));
        lamp.rectTransform.pivot = Vector2.one * .5f;
        lamp.rectTransform.anchoredPosition = new Vector2(1416,-82);
        lamp.rectTransform.localRotation = Quaternion.Euler(0,0,13);
        var flicker = lamp.gameObject.AddComponent<MenuFlicker>();
        flicker.stutter = .96f; flicker.depth = .48f;

        Button Exit(string name,float x,float y,float size,params Vector2[] points)
        {
            var face = Shape(name, Color.clear, points);
            var light = Glow(name+"Light",x,y,size,size,new Color(1,.092f,.038f,.64f));
            return Control(face,light,Color.white,new Color(1,1,1,.23f));
        }
        // 철문 전체 = 게임 시작. 문 위에는 아무 색도 덮지 않고(누르는 영역만), 마우스를 올리면 문의 빨간 등만 밝아진다.
        menu.doorOpensExit = false;
        var door = Shape("DoorButton",Color.clear,new(1178,345),new(1235,300),new(1625,288),
            new(1648,330),new(1648,941),new(1178,941));
        // 빨간 등: 마우스를 올리면 문이 열리므로 열린 문짝의 등 자리(1360,578)에서 빛난다
        var doorLight = Glow("DoorButtonLight",openArt ? 1360 : 1242,openArt ? 578 : 606,130,130,new Color(1,.092f,.038f,.6f));
        menu.doorButton = menu.startButton = Control(door,doorLight,Color.white,new Color(1,1,1,.3f));
        if (doorOpen)
        {
            var hover = door.gameObject.AddComponent<DoorHoverOpen>();
            hover.openArt = doorOpen;
            hover.fadeOut = new[] { signGroup };
        }
        menu.quitButton = Exit("PowerButton",909,800,90,new(886,777),new(934,773),new(935,823),new(886,827));
        menu.loadButton = null;
        menu.additionalMenuText = null;
        EditorUtility.SetDirty(menu);
        return true;
    }
}
