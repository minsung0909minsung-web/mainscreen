using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

// 층 배치도 SVG(Assets/GameFolder/FloorArt~/Map-N.svg, Map-N-Rooms/*.svg)를 읽어 FloorLayout에 넣는다.
//  - 그림: Map-N.svg의 rect/ellipse를 그대로 도형 목록으로(PixelArtGraphic이 메시로 그려 확대해도 선명하다). text는 글자 표시로.
//  - 방: Map-N-Rooms의 파일 하나 = 방 하나. 파일 이름이 방 이름(시작방 = 입구, 일반방-X = 전투방, 나머지 = 특수방),
//    clipPath의 사각형들이 그 방의 칸(100px 격자, 14 x 6).
//  - 문: 두 방 사이 벽에 문짝(밝은 회색 판)이 있거나, 벽이 30px 넘게 끊겨 있으면(통로) 이어진 것으로 본다.
//    문짝 없이 뚫린 통로에는 그림의 다른 문과 똑같은 문짝을 그려 넣는다.
//  - 가구: 원래 그림의 반복되는 상자·책상·선반은 걷어내고, FloorPropPlacer가 Props 폴더의 가구를 방마다 새로 놓는다.
//    뒤질 수 있는 가구(사물함, 캐비닛 ...)가 뒤질 곳이 되고, 층에 들어갈 때마다 이 중 몇 곳에 아이템이 무작위로 숨는다.
//  - 계단: 그림에 없어서, 입구에서 가장 먼(문을 가장 많이 지나는) 전투방의 빈 칸에 계단 그림을 그려 넣는다.
// 폴더 이름 끝의 ~ 때문에 Unity는 이 SVG들을 가져오지 않는다(설치할 때 이 코드만 읽는다).
public static class FloorArtParser
{
    public const string Folder = "Assets/GameFolder/FloorArt~";
    private const int Columns = 14, Rows = 6, Cell = 100;
    private static readonly Vector2 GridOrigin = new Vector2(30, 35);
    private static readonly Regex RectRx = new Regex("<rect x=\"(-?[\\d.]+)\" y=\"(-?[\\d.]+)\" width=\"([\\d.]+)\" height=\"([\\d.]+)\"(?: fill=\"#([0-9a-fA-F]{6})\")?");
    private static readonly Regex EllipseRx = new Regex("<ellipse cx=\"([\\d.]+)\" cy=\"([\\d.]+)\" rx=\"([\\d.]+)\" ry=\"([\\d.]+)\"");
    private static readonly Regex ShapeRx = new Regex("<(rect|ellipse)\\b[^>]*>");
    private static readonly Regex TextRx = new Regex("<text x=\"([\\d.]+)\" y=\"([\\d.]+)\"[^>]*>([^<]*)</text>");
    private static readonly Regex ViewBoxRx = new Regex("viewBox=\"(-?[\\d.]+) (-?[\\d.]+) ([\\d.]+) ([\\d.]+)\"");
    private static readonly Regex StopRx = new Regex("<stop[^>]*stop-color=\"#([0-9a-fA-F]{6})\"[^>]*stop-opacity=\"([\\d.]+)\"");

    private static readonly HashSet<int> WallColors = new HashSet<int> { 0x68706a, 0x8b9082 };
    private static readonly HashSet<int> DoorColors = new HashSet<int> { 0x839393, 0xc2cebd, 0x222c31 };
    public static bool Exists(int floor) => File.Exists($"{Folder}/Map-{floor}.svg");

    // 층 변형: 그려진 배치도 5장에서 층을 더 만든다.
    //  - 위아래 뒤집기(입구는 그대로 왼쪽), 특수방 종류 섞기, 가구 배치·계단 위치 바꾸기
    //  variant 0 = 원본 그대로
    public const int VariantsPerFloor = 5;
    private const int FlipAxis = 671; // 격자(35~635) 기준 뒤집기: 벽이 벽 자리로 그대로 옮겨진다(y' = 671 - y - h)

    public static void Fill(FloorLayout layout, int floor) => Fill(layout, floor, 0);

    public static void Fill(FloorLayout layout, int floor, int variant)
    {
        bool flip = variant % 2 == 1;
        string id = variant == 0 ? floor.ToString() : $"{floor}-{(char)('A' + variant)}";
        var vr = new System.Random(floor * 7919 + variant * 104729);
        int FY(int y, int h) => flip ? FlipAxis - y - h : y;
        string svg = File.ReadAllText($"{Folder}/Map-{floor}.svg");
        var vb = ViewBoxRx.Match(svg);
        int width = Mathf.RoundToInt(F(vb.Groups[3].Value)), height = Mathf.RoundToInt(F(vb.Groups[4].Value));

        // ---- 그림 도형 ----
        var shapes = new List<int>(); var colors = new List<Color32>();
        Color32 glow = new Color32(0x82, 0xdc, 0xbf, 33);
        var stop = StopRx.Match(svg);
        if (stop.Success) glow = Hex(Hex(stop.Groups[1].Value), F(stop.Groups[2].Value));
        var pixels = new int[width * height];
        var tile = new bool[width * height]; // 바닥 타일만 그려진 픽셀(가구를 놓을 수 있는 곳)
        for (int i = 0; i < pixels.Length; i++) pixels[i] = -1;
        // 그림 순서: 바닥 타일(25x25 판 + 무늬) → 가구 → 벽·문·이름표. 가구 구간은 걷어내고 그 자리에 새 가구를 끼워 넣는다.
        var entries = new List<(bool rect, int x, int y, int w, int h, int c)>();
        foreach (Match m in ShapeRx.Matches(svg))
        {
            if (m.Groups[1].Value == "rect")
            {
                var r = RectRx.Match(m.Value);
                if (!r.Success || !r.Groups[5].Success) continue;
                int ry = I(r.Groups[2].Value), rh = I(r.Groups[4].Value);
                entries.Add((true, I(r.Groups[1].Value), FY(ry, rh), I(r.Groups[3].Value), rh, Hex(r.Groups[5].Value)));
            }
            else
            {
                var e = EllipseRx.Match(m.Value);
                if (e.Success) entries.Add((false, I(e.Groups[1].Value), FY(I(e.Groups[2].Value), 0), I(e.Groups[3].Value), I(e.Groups[4].Value), 0));
            }
        }
        int lastTile = entries.FindLastIndex(e => e.rect && e.w == 25 && e.h == 25);
        int firstWall = entries.FindIndex(e => e.rect && e.c == 0x68706a);
        int furnitureStart = lastTile + 4;
        while (furnitureStart < entries.Count && entries[furnitureStart].rect && entries[furnitureStart].h == 1 && entries[furnitureStart].w <= 4) furnitureStart++;
        if (lastTile < 0 || firstWall < furnitureStart) throw new System.Exception($"{floor}층: 바닥·가구·벽 구간을 찾지 못했습니다.");
        int propInsert = 0; // 새 가구를 끼워 넣을 도형 번호
        for (int i = 0; i < entries.Count; i++)
        {
            if (i >= furnitureStart && i < firstWall) continue;
            if (i == firstWall) propInsert = colors.Count;
            var e = entries[i];
            if (!e.rect) { shapes.AddRange(new[] { e.x, e.y, e.w, e.h, 1 }); colors.Add(glow); continue; }
            shapes.AddRange(new[] { e.x, e.y, e.w, e.h, 0 }); colors.Add(Hex(e.c, 1));
            bool isTile = i < furnitureStart;
            for (int yy = Mathf.Max(0, e.y); yy < Mathf.Min(height, e.y + e.h); yy++)
                for (int xx = Mathf.Max(0, e.x); xx < Mathf.Min(width, e.x + e.w); xx++) { pixels[yy * width + xx] = e.c; tile[yy * width + xx] = isTile; }
        }
        int Px(int x, int y) => x < 0 || y < 0 || x >= width || y >= height ? -1 : pixels[y * width + x];

        // ---- 방 ----
        var cells = new int[Rows, Columns];
        for (int r = 0; r < Rows; r++) for (int c = 0; c < Columns; c++) cells[r, c] = -1;
        var rooms = new List<FloorRoom>();
        // 특수방 종류 섞기(변형 2 이상): 특수방 자리는 그대로, 그 자리의 방 종류만 바꾼다
        var specialNames = Directory.GetFiles($"{Folder}/Map-{floor}-Rooms", "*.svg").Select(Path.GetFileNameWithoutExtension)
            .Where(n => n != "시작방" && !n.StartsWith("일반방")).OrderBy(n => n, System.StringComparer.Ordinal).ToList();
        var shuffled = new List<string>(specialNames);
        if (variant >= 2) for (int i = shuffled.Count - 1; i > 0; i--) { int j = vr.Next(i + 1); (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]); }
        var rename = new Dictionary<string, string>();
        for (int i = 0; i < specialNames.Count; i++) rename[specialNames[i]] = shuffled[i];
        foreach (var file in Directory.GetFiles($"{Folder}/Map-{floor}-Rooms", "*.svg").OrderBy(f => f, System.StringComparer.Ordinal))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            string text = File.ReadAllText(file);
            var clip = Regex.Match(text, "<clipPath id=\"room\">(.*?)</clipPath>", RegexOptions.Singleline);
            if (!clip.Success) { Debug.LogWarning("방 칸을 찾지 못함: " + file); continue; }
            int index = rooms.Count;
            var kind = name == "시작방" ? FloorRoomKind.Start : name.StartsWith("일반방") ? FloorRoomKind.Combat : FloorRoomKind.Special;
            rooms.Add(new FloorRoom { name = kind == FloorRoomKind.Start ? "입구" : kind == FloorRoomKind.Combat ? "전투방" : rename[name], kind = kind });
            foreach (Match r in RectRx.Matches(clip.Groups[1].Value))
            {
                int c = Mathf.FloorToInt((F(r.Groups[1].Value) - GridOrigin.x + 4) / Cell), row = Mathf.FloorToInt((F(r.Groups[2].Value) - GridOrigin.y + 5) / Cell);
                if (flip) row = Rows - 1 - row; // 칸 단위로 위아래를 뒤집는다
                if (c >= 0 && c < Columns && row >= 0 && row < Rows) cells[row, c] = index;
            }
        }
        for (int r = 0; r < Rows; r++) for (int c = 0; c < Columns; c++)
            if (cells[r, c] < 0) throw new System.Exception($"{floor}층: 칸 ({c}, {r})이 어느 방에도 속하지 않습니다.");

        // ---- 문 / 통로 ----
        var doorPairs = new List<Vector2Int>(); var doorPoints = new List<Vector2>();
        var gaps = new List<(Vector2Int from, Vector2Int to, bool horizontal)>();
        var passages = new List<Vector2Int>(); // 문과 통로 가운데(가구를 놓지 않는다)
        void Scan(int a, int b, List<Vector2Int> line)
        {
            var key = new Vector2Int(Mathf.Min(a, b), Mathf.Max(a, b)); // 같은 두 방 사이에 통로가 여럿이어도 문짝은 모두 채운다
            var door = new List<int>();
            int bestRun = 0, bestEnd = 0, run = 0;
            for (int i = 0; i < line.Count; i++)
            {
                int c = Px(line[i].x, line[i].y);
                if (DoorColors.Contains(c)) door.Add(i);
                run = !WallColors.Contains(c) && !DoorColors.Contains(c) ? run + 1 : 0;
                if (run > bestRun) { bestRun = run; bestEnd = i; }
            }
            Vector2Int p;
            if (door.Count >= 15) p = line[(door[0] + door[door.Count - 1]) / 2];
            else if (bestRun >= 30)
            {
                p = line[bestEnd - bestRun / 2];
                // 통로 양 끝까지(벽이나 문이 나올 때까지) 넓혀서 기록
                var step = line[1] - line[0];
                var from = line[bestEnd - bestRun + 1]; var to = line[bestEnd];
                while (!WallColors.Contains(Px(from.x - step.x, from.y - step.y)) && !DoorColors.Contains(Px(from.x - step.x, from.y - step.y)) && Px(from.x - step.x, from.y - step.y) >= 0) from -= step;
                while (!WallColors.Contains(Px(to.x + step.x, to.y + step.y)) && !DoorColors.Contains(Px(to.x + step.x, to.y + step.y)) && Px(to.x + step.x, to.y + step.y) >= 0) to += step;
                gaps.Add((from, to, step.x != 0));
            }
            else return;
            passages.Add(p);
            if (!doorPairs.Contains(key)) { doorPairs.Add(key); doorPoints.Add(p); }
        }
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                int a = cells[r, c];
                if (c < Columns - 1 && cells[r, c + 1] != a)
                {
                    int x = (int)GridOrigin.x + 1 + Cell * (c + 1);
                    Scan(a, cells[r, c + 1], Enumerable.Range((int)GridOrigin.y + Cell * r + 8, 85).Select(y => new Vector2Int(x, y)).ToList());
                }
                if (r < Rows - 1 && cells[r + 1, c] != a)
                {
                    int y = (int)GridOrigin.y + 1 + Cell * (r + 1);
                    Scan(a, cells[r + 1, c], Enumerable.Range((int)GridOrigin.x + Cell * c + 8, 85).Select(x => new Vector2Int(x, y)).ToList());
                }
            }

        foreach (var gap in gaps) DrawDoor(shapes, colors, gap.from, gap.to, gap.horizontal);

        // ---- 표 채우기 ----
        var chars = new char[Rows * Columns];
        for (int r = 0; r < Rows; r++) for (int c = 0; c < Columns; c++) chars[r * Columns + c] = (char)('a' + cells[r, c]);
        layout.floor = floor;
        layout.variant = variant;
        layout.id = id;
        layout.columns = Columns; layout.rows = Rows; layout.gridOrigin = GridOrigin; layout.cellSize = Cell;
        layout.cells = new string(chars);
        layout.rooms = rooms.ToArray();
        layout.doors = doorPairs.ToArray();
        layout.doorPoints = doorPoints.ToArray();
        int start = rooms.FindIndex(x => x.kind == FloorRoomKind.Start);
        // 해킹당함 방은 꼭 지나가야 하는 길목 방이면 안 된다(들어가면 게임이 꺼지므로, 그 방을 빼고도 입구에서 다른 모든 방에 갈 수 있어야 한다).
        // 길목이면 길목이 아닌 다른 특수방과 자리를 바꾼다.
        bool Chokepoint(int room)
        {
            var seen = new HashSet<int> { start }; var q = new Queue<int>(); q.Enqueue(start);
            while (q.Count > 0) { int u = q.Dequeue(); for (int v = 0; v < rooms.Count; v++) if (v != room && !seen.Contains(v) && layout.Connected(u, v)) { seen.Add(v); q.Enqueue(v); } }
            return seen.Count < rooms.Count - 1;
        }
        int hackedRoom = rooms.FindIndex(x => x.name == "해킹당함");
        bool hackedSafe = hackedRoom < 0 || !Chokepoint(hackedRoom);
        if (!hackedSafe)
        {
            int swap = Enumerable.Range(0, rooms.Count).Where(i => i != hackedRoom && rooms[i].kind == FloorRoomKind.Special && !Chokepoint(i)).DefaultIfEmpty(-1).First();
            if (swap >= 0)
            {
                string other = rooms[swap].name;
                rooms[swap].name = "해킹당함"; rooms[hackedRoom].name = other;
                string kh = rename.First(kv => kv.Value == "해킹당함").Key, ko = rename.First(kv => kv.Value == other).Key;
                rename[kh] = other; rename[ko] = "해킹당함";
                hackedSafe = true;
            }
            else Debug.LogWarning($"{id}층: 해킹당함 방을 옮길 안전한 특수방이 없습니다.");
        }
        layout.startCell = Enumerable.Range(0, Rows * Columns).Where(i => cells[i / Columns, i % Columns] == start).Select(i => new Vector2Int(i % Columns, i / Columns)).First();
        foreach (var cs in new[] { 3, 2, 4, 1, 5, 0 }) if (cells[cs, layout.startCell.x] == start) { layout.startCell = new Vector2Int(layout.startCell.x, cs); break; }

        // ---- 계단: 입구에서 가장 먼 전투방의, 물건이 가장 적은 칸 가운데 ----
        var dist = new int[rooms.Count]; for (int i = 0; i < dist.Length; i++) dist[i] = -1;
        var queue = new Queue<int>(); dist[start] = 0; queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int u = queue.Dequeue();
            for (int v = 0; v < rooms.Count; v++) if (dist[v] < 0 && layout.Connected(u, v)) { dist[v] = dist[u] + 1; queue.Enqueue(v); }
        }
        // 변형마다 가장 먼 전투방들 중 하나(원본은 가장 먼 방)
        var stairsCandidates = Enumerable.Range(0, rooms.Count).Where(i => rooms[i].kind == FloorRoomKind.Combat)
            .OrderByDescending(i => dist[i]).ThenByDescending(i => cells.Cast<int>().Count(v => v == i)).ToList();
        int stairsRoom = stairsCandidates[variant == 0 ? 0 : vr.Next(Mathf.Min(3, stairsCandidates.Count - 1))];
        var floorColors = FloorColors(pixels, width, height, cells);
        Vector2 best = Vector2.zero; int bestBusy = int.MaxValue;
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                if (cells[r, c] != stairsRoom) continue;
                var center = GridOrigin + new Vector2(c + .5f, r + .5f) * Cell;
                int busy = 0;
                for (int y = -36; y < 36; y++) for (int x = -36; x < 36; x++) if (!floorColors.Contains(Px((int)center.x + x, (int)center.y + y))) busy++;
                if (busy < bestBusy) { bestBusy = busy; best = center; }
            }
        rooms[stairsRoom].hasStairs = true;
        layout.stairsPoint = best;
        DrawStairs(shapes, colors, Vector2Int.RoundToInt(best));

        // ---- 가구 ----
        var props = FloorPropPlacer.Place(floor + 10 * variant, rooms, cells, tile, width, height, passages, best);
        shapes.InsertRange(propInsert * 5, props.baked);
        colors.InsertRange(propInsert, props.bakedColors);
        layout.spots = props.spots.ToArray();
        layout.crates = props.spots.Select(s => s.box).ToArray();

        layout.artSize = new Vector2(width, height);
        layout.art = shapes.ToArray();
        layout.artColors = colors.ToArray();
        var labels = TextRx.Matches(svg).Cast<Match>().ToArray();
        layout.labelPoints = labels.Select(m => new Vector2(F(m.Groups[1].Value), flip ? FlipAxis - (F(m.Groups[2].Value) - 7) : F(m.Groups[2].Value) - 7)).ToArray();
        layout.labels = labels.Select(m => { var n = System.Net.WebUtility.HtmlDecode(m.Groups[3].Value); return rename.TryGetValue(n, out var to) ? to : n; }).ToArray();

        WritePreview(id, width, height, shapes, colors, props.spots);

        // 모든 방에 갈 수 있는지
        int reach = dist.Count(d => d >= 0);
        if (reach != rooms.Count) Debug.LogWarning($"{floor}층: 입구에서 문으로 갈 수 없는 방이 {rooms.Count - reach}개 있습니다.");
        Debug.Log($"FLOOR_ART {id} rooms={rooms.Count} doors={doorPairs.Count}(문짝 채움 {gaps.Count}) props={props.props} spots={props.spots.Count}({string.Join(", ", props.spots.GroupBy(s => s.name).Select(g => g.Key + " " + g.Count()))}) shapes={colors.Count} stairs={rooms[stairsRoom].name}#{stairsRoom} reach={reach} hackedSafe={hackedSafe}");
    }

    // 확인용: 설치한 그림 전체(뒤질 가구 포함)를 Logs/FloorArt-N.svg로. 브라우저로 열어 보면 된다.
    private static void WritePreview(string floor, int width, int height, List<int> shapes, List<Color32> colors, List<FloorSpot> spots)
    {
        var sb = new System.Text.StringBuilder($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\" shape-rendering=\"crispEdges\">");
        void Add(int[] s, Color32[] c)
        {
            for (int i = 0; i < c.Length; i++)
            {
                if (s[i * 5 + 4] != 0) continue;
                sb.Append($"<rect x=\"{s[i * 5]}\" y=\"{s[i * 5 + 1]}\" width=\"{s[i * 5 + 2]}\" height=\"{s[i * 5 + 3]}\" fill=\"#{c[i].r:x2}{c[i].g:x2}{c[i].b:x2}\"/>");
            }
        }
        Add(shapes.ToArray(), colors.ToArray());
        foreach (var spot in spots) Add(spot.art, spot.colors);
        sb.Append("</svg>");
        Directory.CreateDirectory("Logs");
        File.WriteAllText($"Logs/FloorArt-{floor}.svg", sb.ToString());
    }

    // 방 안쪽에서 흔한 색 = 바닥 타일 색
    private static HashSet<int> FloorColors(int[] pixels, int width, int height, int[,] cells)
    {
        var count = new Dictionary<int, int>(); int total = 0;
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
                for (int y = 15; y < 85; y += 2)
                    for (int x = 15; x < 85; x += 2)
                    {
                        int px = (int)GridOrigin.x + c * Cell + x, py = (int)GridOrigin.y + r * Cell + y;
                        if (px >= width || py >= height) continue;
                        int col = pixels[py * width + px]; count[col] = count.TryGetValue(col, out var n) ? n + 1 : 1; total++;
                    }
        return new HashSet<int>(count.Where(kv => kv.Value > total * .01f).Select(kv => kv.Key));
    }

    // 그림에 있는 문짝과 같은 모양(테두리 + 미닫이 두 짝 + 하이라이트 + 청록 표시등)을 통로 가운데에 그린다.
    // 가로 문: 52x10(벽 선보다 5px 위에서 시작), 세로 문: 9x54.
    private static void DrawDoor(List<int> shapes, List<Color32> colors, Vector2Int from, Vector2Int to, bool horizontal)
    {
        void R(int x, int y, int w, int h, int c) { shapes.AddRange(new[] { x, y, w, h, 0 }); colors.Add(Hex(c, 1)); }
        if (horizontal)
        {
            int x = (from.x + to.x + 1) / 2 - 26, y = from.y - 5;
            R(x, y, 52, 10, 0x222c31);
            R(x + 1, y + 1, 24, 8, 0x839393); R(x + 27, y + 1, 24, 8, 0x839393);
            R(x + 1, y + 2, 23, 1, 0xc2cebd); R(x + 27, y + 2, 23, 1, 0xc2cebd);
            R(x + 20, y + 6, 4, 2, 0x88ddbf);
        }
        else
        {
            int x = from.x - 5, y = (from.y + to.y + 1) / 2 - 27;
            R(x, y, 9, 54, 0x222c31);
            R(x + 1, y + 1, 7, 25, 0x839393); R(x + 1, y + 28, 7, 25, 0x839393);
            R(x + 2, y + 1, 1, 24, 0xc2cebd); R(x + 2, y + 28, 1, 24, 0xc2cebd);
            R(x + 5, y + 22, 2, 4, 0x88ddbf);
        }
    }

    // 계단: 바닥에 뚫린 60x60 구멍에 아래로 내려갈수록 어두워지는 계단 다섯 단 + 테두리. 같은 도형 그림이라 확대해도 선명하다.
    private static void DrawStairs(List<int> shapes, List<Color32> colors, Vector2Int center)
    {
        void R(int x, int y, int w, int h, int c) { shapes.AddRange(new[] { center.x + x, center.y + y, w, h, 0 }); colors.Add(Hex(c, 1)); }
        R(-32, -30, 66, 66, 0x0c1114);           // 그림자
        R(-33, -33, 66, 66, 0x192025);           // 바깥 테두리
        R(-31, -31, 62, 62, 0x68706a);           // 테두리 판
        R(-30, -30, 60, 1, 0x8b9082);            // 윗 하이라이트
        R(-27, -27, 54, 54, 0x10171a);           // 구멍
        int[] tread = { 0x5d6862, 0x4c5652, 0x3d4644, 0x2f3736, 0x222a2a };
        int[] riser = { 0x8b9082, 0x6f766f, 0x575e59, 0x434946, 0x313735 };
        for (int i = 0; i < 5; i++)
        {
            int y = -27 + i * 10, inset = i * 2;
            R(-27 + inset, y, 54 - inset * 2, 9, tread[i]);
            R(-27 + inset, y, 54 - inset * 2, 1, riser[i]);
        }
        R(-27, -27, 2, 54, 0x192025); R(25, -27, 2, 54, 0x192025);   // 옆벽
        R(-3, -24, 6, 2, 0x88ddbf); R(-1, -26, 2, 6, 0x88ddbf);       // 위로 화살표(청록 표시등)
        R(-5, -22, 10, 2, 0x88ddbf);
    }

    private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    private static int I(string s) => Mathf.RoundToInt(F(s));
    private static int Hex(string s) => int.Parse(s, NumberStyles.HexNumber);
    private static Color32 Hex(int c, float alpha) => new Color32((byte)(c >> 16), (byte)(c >> 8 & 255), (byte)(c & 255), (byte)Mathf.RoundToInt(alpha * 255));
}
