using System;
using UnityEngine;

public enum FloorRoomKind { Start, Combat, Special }

// 뒤질 수 있는 가구 하나: 이름, 찾았을 때/비었을 때 글, 테두리, 뒤지기 전/뒤진 뒤 그림(그림 픽셀 좌표의 도형)
[Serializable]
public class FloorSpot
{
    public string name, found, empty;
    public Rect box;
    [HideInInspector] public int[] art = new int[0], openedArt = new int[0];
    [HideInInspector] public Color32[] colors = new Color32[0], openedColors = new Color32[0];
}

[Serializable]
public class FloorRoom
{
    public string name;
    public FloorRoomKind kind;
    [Tooltip("계단이 있는 방. 열쇠가 있어야 다음 층으로 올라갈 수 있다.")]
    public bool hasStairs;
}

// 한 층의 배치도: 그림(도형 목록) + 칸(14x6)마다 어느 방인지 + 문으로 이어진 방 쌍과 문 위치.
// FloorMapInstaller(FloorArtParser)가 Assets/GameFolder/FloorArt~의 SVG를 읽어 채운다.
[CreateAssetMenu(menuName = "Game/Floor Layout")]
public class FloorLayout : ScriptableObject
{
    [Tooltip("변형 번호(0 = 그려진 원본). FloorArtParser가 뒤집기·특수방 섞기·가구 배치로 만든다.")]
    public int variant;
    public string id;
    public int floor = 1;
    [Tooltip("그림 크기(SVG 픽셀)")]
    public Vector2 artSize = new Vector2(1460, 670);
    [Tooltip("그림 도형: 5개씩(x, y, 너비, 높이, 종류 0 = 사각형, 1 = 빛 번짐 타원). PixelArtGraphic이 그린다.")]
    [HideInInspector] public int[] art = new int[0];
    [HideInInspector] public Color32[] artColors = new Color32[0];
    [Tooltip("그림 위 글자(특수방 이름)의 가운데와 내용")]
    public Vector2[] labelPoints = new Vector2[0];
    public string[] labels = new string[0];
    public int columns = 14, rows = 6;
    [Tooltip("그림 안에서 격자 왼쪽 위 모서리(픽셀, 위가 0)")]
    public Vector2 gridOrigin = new Vector2(30, 35);
    public float cellSize = 100;
    [Tooltip("칸마다 방 번호(a=0, b=1 ...). 위 줄부터 왼쪽→오른쪽 순서.")]
    [TextArea(3, 8)] public string cells;
    public FloorRoom[] rooms = new FloorRoom[0];
    [Tooltip("문으로 이어진 방 번호 쌍")]
    public Vector2Int[] doors = new Vector2Int[0];
    [Tooltip("doors와 같은 순서. 문이 그려진 위치(그림 픽셀, 위가 0)")]
    public Vector2[] doorPoints = new Vector2[0];
    [Tooltip("계단 그림의 가운데(그림 픽셀, 위가 0)")]
    public Vector2 stairsPoint;
    [Tooltip("뒤질 곳(사물함/캐비닛/선반 ...)의 테두리(그림 픽셀, 위가 0). 들어간 방의 가구를 누르면 아이템이 나올 수 있다.")]
    public Rect[] crates = new Rect[0];
    [Tooltip("crates와 같은 순서. 가구 이름, 글, 그림")]
    public FloorSpot[] spots = new FloorSpot[0];
    [Tooltip("층에 들어왔을 때 서 있는 칸(왼쪽 끝)")]
    public Vector2Int startCell = new Vector2Int(0, 3);

    public int RoomAt(int column, int row) => cells[row * columns + column] - 'a';
    public int StartRoom => RoomAt(startCell.x, startCell.y);
    public int StairsRoom => Array.FindIndex(rooms, r => r.hasStairs);

    public int CrateRoom(int crate)
    {
        var c = crates[crate].center;
        int col = Mathf.Clamp((int)((c.x - gridOrigin.x) / cellSize), 0, columns - 1);
        int row = Mathf.Clamp((int)((c.y - gridOrigin.y) / cellSize), 0, rows - 1);
        return RoomAt(col, row);
    }

    public bool Connected(int a, int b) => DoorIndex(a, b) >= 0;

    public int DoorIndex(int a, int b)
    {
        for (int i = 0; i < doors.Length; i++)
            if ((doors[i].x == a && doors[i].y == b) || (doors[i].x == b && doors[i].y == a)) return i;
        return -1;
    }

    // 방이 차지하는 칸들의 테두리 상자(그림 픽셀, 위가 0)
    public Rect RoomBounds(int room)
    {
        int minC = columns, minR = rows, maxC = -1, maxR = -1;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                if (RoomAt(c, r) == room) { minC = Mathf.Min(minC, c); maxC = Mathf.Max(maxC, c); minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r); }
        if (maxC < 0) return new Rect(gridOrigin, Vector2.zero);
        return new Rect(gridOrigin.x + minC * cellSize, gridOrigin.y + minR * cellSize, (maxC - minC + 1) * cellSize, (maxR - minR + 1) * cellSize);
    }
}
