using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 메인 화면 '맵': 지금까지 발견한 층 구조. 왼쪽은 층 목록(그려진 배치도 5장 x 변형 5), 오른쪽은 고른 층의 배치도.
// 한 번도 들어가 보지 못한 층은 '???', 들어가 본 층은 가 본 방만 보이고 나머지는 어둠에 가려진다.
// 화면 틀은 MapAtlasInstaller(ItemCodexInstaller 안)가 만든다(도감과 같은 파란 CRT 스타일).
public class MapAtlasScreen : MonoBehaviour
{
    public FloorLayout[] floors = new FloorLayout[0];
    public SettingsCrtTransition transition;
    public Button closeButton, footerCloseButton;
    public TMP_Text countText, floorTitle, floorInfo, emptyText;
    public Button[] floorButtons = new Button[0];
    public TMP_Text[] floorLabels = new TMP_Text[0];
    public Graphic[] floorFrames = new Graphic[0];
    [Header("배치도")]
    public RectTransform mapBox;
    public PixelArtGraphic mapArt;
    public RectTransform spotLayer, labelLayer;
    public RawImage fogImage;

    public event Action BackRequested;
    public int Selected { get; private set; } = -1;
    public bool IsAnimating => transition != null && transition.IsAnimating;
    public Button DefaultFocus => Selected >= 0 && Selected < floorButtons.Length ? floorButtons[Selected] : closeButton;

    private bool wired, closing;
    private Texture2D fog;
    private const int FogScale = 10;

    private void Wire()
    {
        if (wired) return;
        wired = true;
        for (int i = 0; i < floorButtons.Length; i++) { int k = i; floorButtons[i].onClick.AddListener(() => Select(k)); }
        if (closeButton != null) closeButton.onClick.AddListener(RequestClose);
        if (footerCloseButton != null) footerCloseButton.onClick.AddListener(RequestClose);
    }

    public void Open()
    {
        Wire();
        closing = false;
        Refresh();
        int first = Array.FindIndex(floors, f => MapDiscovery.IsFound(f));
        Select(Selected >= 0 && Selected < floors.Length && MapDiscovery.IsFound(floors[Selected]) ? Selected : Mathf.Max(0, first));
        if (transition != null) transition.PlayOpen();
    }

    public void RequestClose()
    {
        if (transition == null || !gameObject.activeInHierarchy) { BackRequested?.Invoke(); return; }
        if (closing) return;
        closing = true;
        transition.PlayClose(() => { closing = false; BackRequested?.Invoke(); });
    }

    public void Refresh()
    {
        int found = 0;
        for (int i = 0; i < floorButtons.Length; i++)
        {
            var f = i < floors.Length ? floors[i] : null;
            floorButtons[i].gameObject.SetActive(f != null);
            if (f == null) continue;
            bool open = MapDiscovery.IsFound(f);
            if (open) found++;
            floorLabels[i].text = open ? f.id : "???";
            floorLabels[i].color = open ? BlueText : LockedText;
        }
        if (countText != null) countText.text = $"발견한 층 {found} / {floors.Length}";
    }

    private static readonly Color BlueText = new Color(.97f, .98f, 1f), LockedText = new Color(.5f, .56f, .78f);

    public void Select(int index)
    {
        if (index < 0 || index >= floors.Length) return;
        Selected = index;
        for (int i = 0; i < floorFrames.Length; i++) if (floorFrames[i] != null) floorFrames[i].enabled = i == index;
        var f = floors[index];
        bool open = MapDiscovery.IsFound(f);
        mapBox.gameObject.SetActive(open);
        emptyText.gameObject.SetActive(!open);
        if (!open)
        {
            floorTitle.text = "???";
            floorInfo.text = "아직 들어가 보지 못한 층이다.";
            return;
        }
        int rooms = MapDiscovery.RoomCount(f);
        floorTitle.text = $"배치도 {f.id}";
        floorInfo.text = $"발견한 방 {rooms} / {f.rooms.Length}" + (rooms >= f.rooms.Length ? "   ·   모두 탐색" : "");
        ShowFloor(f);
    }

    public bool IsRoomVisible(int room) => Selected >= 0 && MapDiscovery.IsRoomFound(floors[Selected], room);

    private void ShowFloor(FloorLayout f)
    {
        // 배치도를 상자에 맞게 축소(비율 유지)
        var box = mapBox.rect.size;
        float scale = Mathf.Min(box.x / f.artSize.x, box.y / f.artSize.y);
        var art = mapArt.rectTransform;
        art.sizeDelta = f.artSize; art.localScale = new Vector3(scale, scale, 1);
        mapArt.SetArt(f.artSize, f.art, f.artColors);
        // 뒤질 수 있는 가구(배치도 그림에 들어 있지 않고 따로 그린다)
        for (int i = spotLayer.childCount - 1; i >= 0; i--) Destroy(spotLayer.GetChild(i).gameObject);
        for (int i = 0; i < f.spots.Length; i++)
        {
            var go = new GameObject("Spot", typeof(RectTransform), typeof(CanvasRenderer), typeof(PixelArtGraphic)); go.layer = gameObject.layer;
            var r = (RectTransform)go.transform; r.SetParent(spotLayer, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = f.artSize;
            var g = go.GetComponent<PixelArtGraphic>(); g.raycastTarget = false; g.SetArt(f.artSize, f.spots[i].art, f.spots[i].colors);
        }
        // 특수방 이름: 가 본 방만
        for (int i = labelLayer.childCount - 1; i >= 0; i--) Destroy(labelLayer.GetChild(i).gameObject);
        for (int i = 0; i < f.labels.Length && i < f.labelPoints.Length; i++)
        {
            var p = f.labelPoints[i];
            int col = Mathf.Clamp((int)((p.x - f.gridOrigin.x) / f.cellSize), 0, f.columns - 1);
            int row = Mathf.Clamp((int)((p.y + 20 - f.gridOrigin.y) / f.cellSize), 0, f.rows - 1);
            if (!MapDiscovery.IsRoomFound(f, f.RoomAt(col, row))) continue;
            var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)); go.layer = gameObject.layer;
            var r = (RectTransform)go.transform; r.SetParent(labelLayer, false);
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(.5f, .5f);
            r.anchoredPosition = new Vector2(p.x, -p.y); r.sizeDelta = new Vector2(240, 30);
            var t = go.GetComponent<TextMeshProUGUI>(); t.text = f.labels[i]; t.font = floorTitle.font; t.fontSize = 18; t.color = Color.white;
            t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.raycastTarget = false;
        }
        PaintFog(f);
    }

    // 가 보지 않은 방은 어둠으로(가장자리는 흐리게 번진다)
    private void PaintFog(FloorLayout f)
    {
        int w = Mathf.CeilToInt(f.artSize.x / FogScale), h = Mathf.CeilToInt(f.artSize.y / FogScale);
        if (fog == null || fog.width != w || fog.height != h)
        {
            fog = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "AtlasDarkness" };
            fogImage.texture = fog;
        }
        var v = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = (x + .5f) * FogScale, py = f.artSize.y - (y + .5f) * FogScale;
                int c = Mathf.Clamp(Mathf.FloorToInt((px - f.gridOrigin.x) / f.cellSize), 0, f.columns - 1);
                int r = Mathf.Clamp(Mathf.FloorToInt((py - f.gridOrigin.y) / f.cellSize), 0, f.rows - 1);
                v[y * w + x] = MapDiscovery.IsRoomFound(f, f.RoomAt(c, r)) ? 0 : 1;
            }
        for (int pass = 0; pass < 2; pass++)
        {
            var b = new float[v.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float sum = 0; int n = 0;
                    for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
                    {
                        int xx = Mathf.Clamp(x + dx, 0, w - 1), yy = Mathf.Clamp(y + dy, 0, h - 1);
                        sum += v[yy * w + xx]; n++;
                    }
                    b[y * w + x] = sum / n;
                }
            v = b;
        }
        var px32 = new Color32[w * h];
        for (int i = 0; i < v.Length; i++) px32[i] = new Color32(1, 2, 8, (byte)Mathf.RoundToInt(Mathf.Clamp01(v[i] * 1.15f) * 245));
        fog.SetPixels32(px32); fog.Apply();
    }
}
