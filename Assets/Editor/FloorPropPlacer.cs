using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

// 배치도에 꾸미기 가구를 놓는다(설치할 때 한 번, 층·방마다 정해진 씨앗으로 늘 같은 배치).
// 가구 그림: Assets/GameFolder/FloorArt~/Props/**/이름_상태.svg (48x48 픽셀 그림, 사각형만).
//  - 전투방: 방마다 테마 하나(사무실 / 창고 / 전산실 / 당직실)를 골라 그 테마의 가구를 벽을 따라 놓는다.
//  - 특수방: 그 방 전용 가구 세 가지(템 합성방이면 합성기·분류함·출력 트레이 ...).
//  - 입구: 사물함, 게시판, 소화기.
//  - 어느 방이든 바닥에 얼룩·균열·파편을 조금씩 흩뿌린다(버려진 연구소 분위기).
//  - 뒤질 수 있는 가구(사물함, 캐비닛, 선반, 책상 ...)는 따로 모아 FloorSpot으로 돌려준다. 뒤지면 '뒤진 뒤' 그림으로 바뀐다.
// 문 앞, 계단, 벽, 방 이름표, 다른 가구와 겹치지 않게 놓는다.
public static class FloorPropPlacer
{
    private const string PropFolder = FloorArtParser.Folder + "/Props";
    private const int Columns = 14, Rows = 6, Cell = 100;
    private static readonly Vector2Int Origin = new Vector2Int(30, 35);
    private static readonly Regex RectRx = new Regex("<rect x=\"(\\d+)\" y=\"(\\d+)\" width=\"(\\d+)\" height=\"(\\d+)\" fill=\"#([0-9a-fA-F]{6})\"");

    private enum Mode { Edge, Wall, Center, Floor }

    private class Art { public List<int> rects = new List<int>(); public RectInt bounds; } // rects: x, y, w, h, color

    // 뒤질 수 있는 가구: 처음 그림 / 뒤진 뒤 그림 / 찾았을 때 / 비었을 때
    private class Search { public string start, opened, found, empty; }
    private static readonly Dictionary<string, Search> Searchable = new Dictionary<string, Search>
    {
        { "개인 사물함", new Search { start = "기본", opened = "문 열림", found = "사물함 안에서 찾았다", empty = "사물함은 텅 비어 있다." } },
        { "문서 캐비닛", new Search { start = "기본", opened = "뒤진 상태", found = "캐비닛 서랍에서 찾았다", empty = "서랍에는 서류 뭉치뿐이다." } },
        { "부품 상자", new Search { start = "기본", opened = "개봉", found = "부품 상자 안에서 찾았다", empty = "녹슨 나사만 굴러다닌다." } },
        { "철제 선반", new Search { start = "적재", opened = "기본", found = "선반 위에서 찾았다", empty = "선반 위에는 먼지만 쌓여 있다." } },
        { "운반 팔레트", new Search { start = "적재", opened = "기본", found = "짐 더미 사이에서 찾았다", empty = "빈 포장재뿐이다." } },
        { "사무용 책상", new Search { start = "기본", opened = "어질러짐", found = "책상 서랍에서 찾았다", empty = "책상 서랍에는 서류뿐이다." } },
        { "철제 쓰레기통", new Search { start = "기본", opened = "넘침", found = "쓰레기통을 뒤져 찾았다", empty = "구겨진 종이뿐이다." } },
        { "청소 카트", new Search { start = "기본", opened = "사용 중", found = "청소 카트 바구니에서 찾았다", empty = "걸레와 빈 세제 통뿐이다." } },
    };

    // 꾸미기 가구가 '부서진 그림'으로 나올 때 쓰는 상태(버려진 연구소라 35% 정도는 망가져 있다)
    private static readonly Dictionary<string, string> Broken = new Dictionary<string, string>
    {
        { "CRT 모니터", "브라운관 파손" }, { "데스크톱 본체", "케이스 파손" }, { "키보드", "키캡 탈락" }, { "프린터", "용지 걸림" },
        { "감시 카메라", "렌즈 파손" }, { "배관 밸브", "녹슮" }, { "벽걸이 소화기", "사용 완료" }, { "환풍구", "덮개 파손" },
        { "형광등", "한쪽 소등" }, { "회전 의자", "등받이 파손" }, { "게시판", "공고 부착" },
    };

    // 한 덩어리로 놓는 가구(앞 = 먼저 그림). dx, dy는 첫 가구 기준 픽셀.
    private class Part { public string name, state; public int dx, dy; }
    private class Recipe { public Mode mode; public Part[] parts; }
    private static Recipe R(Mode mode, params (string name, int dx, int dy)[] parts) =>
        new Recipe { mode = mode, parts = parts.Select(p => new Part { name = p.name, dx = p.dx, dy = p.dy }).ToArray() };
    private static Recipe One(string name, Mode mode = Mode.Edge, string state = null) =>
        new Recipe { mode = mode, parts = new[] { new Part { name = name, state = state } } };

    private static readonly Recipe Desk = R(Mode.Edge, ("회전 의자", 4, -16), ("사무용 책상", 0, 0));          // 책상 뒤에 의자
    private static readonly Recipe Workstation = R(Mode.Edge, ("CRT 모니터", 0, 0), ("데스크톱 본체", 32, 0), ("키보드", 0, 22));
    private static readonly Recipe BreakTable = R(Mode.Center, ("회전 의자", 4, -16), ("접이식 테이블", 0, 0));

    private static readonly Dictionary<string, Recipe[]> Themes = new Dictionary<string, Recipe[]>
    {
        { "사무실", new[] { Desk, One("문서 캐비닛"), One("철제 쓰레기통"), Desk, One("프린터"), One("문서 캐비닛") } },
        { "창고", new[] { One("철제 선반"), One("운반 팔레트"), One("부품 상자"), One("청소 카트"), One("철제 선반"), One("부품 상자", Mode.Floor) } },
        { "전산실", new[] { Workstation, One("문서 캐비닛"), Workstation, Desk, One("프린터"), One("철제 쓰레기통") } },
        { "당직실", new[] { One("개인 사물함"), One("개인 사물함"), BreakTable, One("청소 카트"), One("철제 쓰레기통"), One("부품 상자") } },
    };
    private static readonly Dictionary<string, string[]> ThemeWalls = new Dictionary<string, string[]>
    {
        { "사무실", new[] { "게시판", "형광등", "벽걸이 소화기" } },
        { "창고", new[] { "벽걸이 소화기", "배관 밸브", "형광등" } },
        { "전산실", new[] { "감시 카메라", "환풍구", "형광등" } },
        { "당직실", new[] { "배관 밸브", "환풍구", "게시판" } },
    };

    // 특수방 전용 가구(방 이름에 들어 있는 낱말로 찾는다)와 그 방 분위기에 맞는 바닥 흔적
    private static readonly (string room, Recipe[] props, string[] decals)[] SpecialRooms =
    {
        ("템 합성방", new[] { One("이중 투입 합성기", Mode.Center), One("부품 분류함"), One("출력 트레이") }, new[] { "기름 얼룩", "뜯긴 전선" }),
        ("약물방", new[] { One("약품 냉장고"), One("투약 의자", Mode.Center), One("앰풀 보관대") }, new[] { "깨진 유리", "물웅덩이" }),
        ("휴게실", new[] { One("접이식 침상"), One("식수 배급기"), One("응급 처치함") }, new[] { "물웅덩이", "먼지 발자국" }),
        ("통신실", new[] { One("대원 교대 단말기", Mode.Center), One("단파 무전기"), One("배선 패널", Mode.Wall) }, new[] { "뜯긴 전선", "버려진 서류" }),
        ("도박장", new[] { One("판돈 테이블", Mode.Center), One("양자택일 단말기"), One("칩 보관함") }, new[] { "버려진 서류", "먼지 발자국" }),
        ("시간과 공간의 방", new[] { One("십 분 타이머", Mode.Wall), One("대기 벤치", Mode.Center), One("보상 배출기") }, new[] { "먼지 발자국", "바닥 균열" }),
        ("해킹당함", new[] { One("서버 랙", Mode.Edge, "과열"), One("서버 랙"), One("오염된 CRT", Mode.Edge, "화면 오류"), One("전원 차단반", Mode.Wall, "트립") }, new[] { "뜯긴 전선", "그을음" }),
    };
    private static readonly string[] Decals = { "그을음", "기름 얼룩", "녹물 자국", "먼지 발자국", "물웅덩이", "깨진 유리", "뜯긴 전선", "바닥 균열", "버려진 서류", "석고 잔해" };

    private static Dictionary<string, Dictionary<string, Art>> library;

    public class Result
    {
        public List<int> baked = new List<int>(); public List<Color32> bakedColors = new List<Color32>(); // 꾸미기(바닥 흔적 + 가구) 도형
        public List<FloorSpot> spots = new List<FloorSpot>();
        public int props;
    }

    // tile: 바닥 타일만 그려진 픽셀(가구를 놓을 수 있는 곳). passages: 문과 통로 가운데.
    public static Result Place(int floor, List<FloorRoom> rooms, int[,] cells, bool[] tile, int width, int height, List<Vector2Int> passages, Vector2 stairs)
    {
        library = library ?? Load();
        var result = new Result();
        var blocked = new bool[width * height];
        for (int i = 0; i < blocked.Length; i++) blocked[i] = !tile[i];
        void Block(int x0, int y0, int x1, int y1)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(height, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(width, x1); x++) blocked[y * width + x] = true;
        }
        foreach (var p in passages) Block(p.x - 34, p.y - 34, p.x + 34, p.y + 34);   // 문 앞은 비워 둔다
        Block((int)stairs.x - 42, (int)stairs.y - 42, (int)stairs.x + 42, (int)stairs.y + 42);

        var wall = Integral(width, height, i => !tile[i]);
        var furniture = new bool[width * height]; // 이미 놓은 가구(너무 붙어서 줄지어 서지 않게)
        int[] free = null, near = null;
        void Refresh() { free = Integral(width, height, i => blocked[i]); near = Integral(width, height, i => furniture[i]); }
        Refresh();
        int Sum(int[] t, int x0, int y0, int x1, int y1)
        {
            x0 = Mathf.Clamp(x0, 0, width); x1 = Mathf.Clamp(x1, 0, width); y0 = Mathf.Clamp(y0, 0, height); y1 = Mathf.Clamp(y1, 0, height);
            if (x1 <= x0 || y1 <= y0) return 0;
            int W = width + 1;
            return t[y1 * W + x1] - t[y0 * W + x1] - t[y1 * W + x0] + t[y0 * W + x0];
        }
        int RoomAt(int x, int y)
        {
            int c = (x - Origin.x) / Cell, r = (y - Origin.y) / Cell;
            return x < Origin.x || y < Origin.y || c >= Columns || r >= Rows ? -1 : cells[r, c];
        }

        // 그림 조각들을 합친 덩어리(도형 + 테두리)
        (List<int> rects, RectInt box) Build(Recipe recipe, System.Random rng, bool opened)
        {
            var rects = new List<int>(); RectInt box = default; bool first = true;
            foreach (var part in recipe.parts)
            {
                string state = part.state;
                if (state == null)
                {
                    if (Searchable.TryGetValue(part.name, out var s)) state = opened ? s.opened : s.start;
                    else state = Broken.TryGetValue(part.name, out var b) && rng.NextDouble() < .35 ? b : "기본";
                }
                var art = Get(part.name, state);
                for (int i = 0; i < art.rects.Count; i += 5)
                    rects.AddRange(new[] { art.rects[i] + part.dx, art.rects[i + 1] + part.dy, art.rects[i + 2], art.rects[i + 3], art.rects[i + 4] });
                var b2 = new RectInt(art.bounds.x + part.dx, art.bounds.y + part.dy, art.bounds.width, art.bounds.height);
                if (first) { box = b2; first = false; }
                else box = new RectInt(Mathf.Min(box.xMin, b2.xMin), Mathf.Min(box.yMin, b2.yMin), 0, 0) { xMax = Mathf.Max(box.xMax, b2.xMax), yMax = Mathf.Max(box.yMax, b2.yMax) };
            }
            return (rects, box);
        }

        // 방 안에서 가장 알맞은 자리. 없으면 null.
        Vector2Int? FindSpot(int room, RectInt box, Mode mode, System.Random rng, Vector2 roomCenter)
        {
            Vector2Int? best = null; double bestScore = double.MinValue;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    if (cells[r, c] != room) continue;
                    int cx = Origin.x + c * Cell, cy = Origin.y + r * Cell;
                    for (int oy = cy - box.yMin; oy < cy + Cell - box.yMin; oy += 3)
                        for (int ox = cx - box.xMin; ox < cx + Cell - box.xMin; ox += 3)
                        {
                            int x0 = ox + box.xMin, y0 = oy + box.yMin, x1 = ox + box.xMax, y1 = oy + box.yMax;
                            if (RoomAt(x0 - 2, y0 - 2) != room || RoomAt(x1 + 2, y0 - 2) != room || RoomAt(x0 - 2, y1 + 2) != room || RoomAt(x1 + 2, y1 + 2) != room) continue;
                            if (Sum(free, x0 - 2, y0 - 2, x1 + 2, y1 + 2) > 0) continue;
                            int w = x1 - x0, h = y1 - y0;
                            double top = Sum(wall, x0, y0 - 6, x1, y0 - 2) / (4.0 * w);
                            double left = Sum(wall, x0 - 6, y0, x0 - 2, y1) / (4.0 * h);
                            double right = Sum(wall, x1 + 2, y0, x1 + 6, y1) / (4.0 * h);
                            double bottom = Sum(wall, x0, y1 + 2, x1, y1 + 6) / (4.0 * w);
                            double score;
                            switch (mode)
                            {
                                case Mode.Wall:
                                    if (top < .8) continue;
                                    score = rng.NextDouble();
                                    break;
                                case Mode.Edge:
                                    score = (top > .6 ? 3 : 0) + (left > .6 ? 2.5 : 0) + (right > .6 ? 2.5 : 0) + (bottom > .6 ? 1 : 0) + rng.NextDouble() * 1.5;
                                    if (top + left + right + bottom < .6) score -= 4; // 벽에서 떨어진 자리는 마지막 수단
                                    break;
                                case Mode.Center:
                                    score = -Vector2.Distance(new Vector2((x0 + x1) / 2f, (y0 + y1) / 2f), roomCenter) + rng.NextDouble() * 25;
                                    break;
                                default:
                                    score = rng.NextDouble();
                                    break;
                            }
                            if (mode != Mode.Floor && Sum(near, x0 - 14, y0 - 14, x1 + 14, y1 + 14) > 0) score -= 1.6; // 다른 가구와 조금 띄운다
                            if (score > bestScore) { bestScore = score; best = new Vector2Int(ox, oy); }
                        }
                }
            return best;
        }

        var decalList = new List<(List<int> rects, Vector2Int at)>();
        var propList = new List<(List<int> rects, Vector2Int at, int sortY)>();

        bool Put(int room, Recipe recipe, System.Random rng, Vector2 center)
        {
            var (rects, box) = Build(recipe, rng, false);
            var at = FindSpot(room, box, recipe.mode, rng, center);
            if (at == null) return false;
            var o = at.Value;
            Block(o.x + box.xMin - 3, o.y + box.yMin - 3, o.x + box.xMax + 3, o.y + box.yMax + 3);
            for (int y = Mathf.Max(0, o.y + box.yMin); y < Mathf.Min(height, o.y + box.yMax); y++)
                for (int x = Mathf.Max(0, o.x + box.xMin); x < Mathf.Min(width, o.x + box.xMax); x++) furniture[y * width + x] = true;
            Refresh();
            bool search = recipe.parts.Any(p => p.state == null && Searchable.ContainsKey(p.name));
            if (search)
            {
                var key = recipe.parts.First(p => Searchable.ContainsKey(p.name)).name;
                var info = Searchable[key];
                var opened = Build(recipe, new System.Random(rng.Next()), true).rects;
                var spot = new FloorSpot
                {
                    name = key, found = info.found, empty = info.empty,
                    box = new Rect(o.x + box.xMin, o.y + box.yMin, box.width, box.height),
                };
                (spot.art, spot.colors) = Pack(rects, o);
                (spot.openedArt, spot.openedColors) = Pack(opened, o);
                result.spots.Add(spot);
            }
            else propList.Add((rects, o, o.y + box.yMax));
            result.props++;
            return true;
        }

        void Scatter(int room, string[] names, int count, System.Random rng, Vector2 center)
        {
            for (int i = 0; i < count; i++)
            {
                string name = names[rng.Next(names.Length)];
                var states = library.TryGetValue(name, out var s) ? s.Keys.ToArray() : new string[0];
                if (states.Length == 0) continue;
                var art = Get(name, states[rng.Next(states.Length)]);
                var at = FindSpot(room, art.bounds, Mode.Floor, rng, center);
                if (at == null) continue;
                // 바닥 흔적은 가구 아래에 깔리므로 서로 겹치지만 않게(다른 가구 자리는 막지 않는다)
                var o = at.Value;
                Block(o.x + art.bounds.xMin, o.y + art.bounds.yMin, o.x + art.bounds.xMax, o.y + art.bounds.yMax);
                Refresh();
                decalList.Add((art.rects, o));
            }
        }

        for (int room = 0; room < rooms.Count; room++)
        {
            var rng = new System.Random(floor * 1000 + room * 37 + 11);
            int cellCount = cells.Cast<int>().Count(v => v == room);
            Vector2 center = Vector2.zero;
            for (int r = 0; r < Rows; r++) for (int c = 0; c < Columns; c++) if (cells[r, c] == room) center += new Vector2(Origin.x + (c + .5f) * Cell, Origin.y + (r + .5f) * Cell);
            center /= Mathf.Max(1, cellCount);
            var info = rooms[room];
            if (info.kind == FloorRoomKind.Start)
            {
                Put(room, One("게시판", Mode.Wall, "공고 부착"), rng, center);
                Put(room, One("벽걸이 소화기", Mode.Wall), rng, center);
                Put(room, One("개인 사물함"), rng, center);
                Put(room, One("개인 사물함"), rng, center);
                Scatter(room, new[] { "먼지 발자국", "석고 잔해" }, 2, rng, center);
                continue;
            }
            if (info.kind == FloorRoomKind.Special)
            {
                var special = SpecialRooms.FirstOrDefault(s => info.name.Contains(s.room));
                if (special.props != null)
                {
                    foreach (var recipe in special.props) Put(room, recipe, rng, center);
                    Scatter(room, special.decals, 1 + rng.Next(2), rng, center);
                }
                continue;
            }
            // 전투방: 테마 하나
            var themeName = Themes.Keys.ElementAt(rng.Next(Themes.Count));
            var theme = Themes[themeName];
            int want = Mathf.Clamp(cellCount - (info.hasStairs ? 1 : 0), 2, 5);
            int start = rng.Next(theme.Length);
            for (int i = 0, placed = 0; i < theme.Length * 2 && placed < want; i++)
                if (Put(room, theme[(start + i) % theme.Length], rng, center)) placed++;
            var walls = ThemeWalls[themeName];
            for (int i = 0; i < 1 + cellCount / 4; i++) Put(room, One(walls[rng.Next(walls.Length)], Mode.Wall), rng, center);
            Scatter(room, Decals, cellCount / 2 + 1 + rng.Next(2), rng, center);
        }

        // 바닥 흔적 먼저, 그다음 가구(아래쪽에 있는 것을 나중에 그려 앞에 보이게)
        foreach (var d in decalList) Append(result, d.rects, d.at);
        foreach (var p in propList.OrderBy(p => p.sortY)) Append(result, p.rects, p.at);
        return result;
    }

    private static void Append(Result result, List<int> rects, Vector2Int at)
    {
        for (int i = 0; i < rects.Count; i += 5)
        {
            result.baked.AddRange(new[] { rects[i] + at.x, rects[i + 1] + at.y, rects[i + 2], rects[i + 3], 0 });
            result.bakedColors.Add(Color(rects[i + 4]));
        }
    }

    private static (int[], Color32[]) Pack(List<int> rects, Vector2Int at)
    {
        var shapes = new List<int>(); var colors = new List<Color32>();
        for (int i = 0; i < rects.Count; i += 5)
        {
            shapes.AddRange(new[] { rects[i] + at.x, rects[i + 1] + at.y, rects[i + 2], rects[i + 3], 0 });
            colors.Add(Color(rects[i + 4]));
        }
        return (shapes.ToArray(), colors.ToArray());
    }

    private static Color32 Color(int c) => new Color32((byte)(c >> 16), (byte)(c >> 8 & 255), (byte)(c & 255), 255);

    private static Art Get(string name, string state)
    {
        if (library.TryGetValue(name, out var states) && (states.TryGetValue(state, out var art) || states.TryGetValue("기본", out art))) return art;
        throw new System.Exception($"가구 그림이 없습니다: {name}_{state}.svg ({PropFolder})");
    }

    private static int[] Integral(int width, int height, System.Func<int, bool> on)
    {
        int W = width + 1;
        var t = new int[W * (height + 1)];
        for (int y = 0; y < height; y++)
        {
            int row = 0;
            for (int x = 0; x < width; x++)
            {
                if (on(y * width + x)) row++;
                t[(y + 1) * W + x + 1] = t[y * W + x + 1] + row;
            }
        }
        return t;
    }

    private static Dictionary<string, Dictionary<string, Art>> Load()
    {
        var lib = new Dictionary<string, Dictionary<string, Art>>();
        if (!Directory.Exists(PropFolder)) throw new System.Exception("가구 그림 폴더가 없습니다: " + PropFolder);
        foreach (var file in Directory.GetFiles(PropFolder, "*.svg", SearchOption.AllDirectories))
        {
            string stem = Path.GetFileNameWithoutExtension(file);
            int cut = stem.LastIndexOf('_');
            if (cut <= 0) continue;
            string name = stem.Substring(0, cut), state = stem.Substring(cut + 1);
            var art = new Art(); int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            foreach (Match m in RectRx.Matches(File.ReadAllText(file)))
            {
                int x = int.Parse(m.Groups[1].Value), y = int.Parse(m.Groups[2].Value), w = int.Parse(m.Groups[3].Value), h = int.Parse(m.Groups[4].Value);
                art.rects.AddRange(new[] { x, y, w, h, int.Parse(m.Groups[5].Value, System.Globalization.NumberStyles.HexNumber) });
                x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y); x1 = Mathf.Max(x1, x + w); y1 = Mathf.Max(y1, y + h);
            }
            if (art.rects.Count == 0) continue;
            art.bounds = new RectInt(x0, y0, x1 - x0, y1 - y0);
            if (!lib.TryGetValue(name, out var states)) lib[name] = states = new Dictionary<string, Art>();
            states[state] = art;
        }
        return lib;
    }
}
