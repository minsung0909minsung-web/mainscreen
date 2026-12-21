using UnityEngine;
using UnityEngine.UI;

// Shared only by the character archive and deployment screens.
public static class CrewPalette
{
    public static readonly Color Back = new Color32(13,18,21,255);
    public static readonly Color Card = new Color32(25,33,38,255);
    public static readonly Color Selected = new Color32(48,36,34,255);
    public static readonly Color Edge = new Color32(65,79,85,255);
    public static readonly Color Line = new Color32(49,62,67,255);
    public static readonly Color Ink = new Color32(240,239,229,255);
    public static readonly Color Muted = new Color32(170,185,187,255);
    public static readonly Color Signal = new Color32(255,100,67,255);
    public static readonly Color Mint = new Color32(130,228,193,255);
    public static readonly Color Rust = new Color32(115,44,32,255);
}

// A recessed display with registration marks. No textures or per-frame updates.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CrewDisplay : MaskableGraphic
{
    [Tooltip("파란 CRT 화면(캐릭터 관리 창)에 맞춘 색")]
    public bool crt;
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        void Strip(float x, float y, float width, float height, Color32 lower, Color32 upper)
        {
            int n = mesh.currentVertCount;
            mesh.AddVert(new Vector2(x,y),lower,Vector2.zero);
            mesh.AddVert(new Vector2(x,y+height),upper,Vector2.zero);
            mesh.AddVert(new Vector2(x+width,y+height),upper,Vector2.zero);
            mesh.AddVert(new Vector2(x+width,y),lower,Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2);
            mesh.AddTriangle(n,n+2,n+3);
        }
        if (crt) Strip(r.xMin,r.yMin,r.width,r.height,new Color32(2,8,52,235),new Color32(14,34,128,235));
        else Strip(r.xMin,r.yMin,r.width,r.height,new Color32(16,24,29,255),new Color32(41,63,67,255));
        Color32 tick = crt ? new Color32(190,205,255,90) : new Color32(156,204,193,90);
        for(int i=1;i<16;i++)
        {
            float w = i%4 == 0 ? 14 : 6;
            float y = r.yMin + r.height*i/16;
            Strip(r.xMin+8,y,w,2,tick,tick);
            Strip(r.xMax-8-w,y,w,2,tick,tick);
        }
    }
}
