using UnityEngine;

// GG-LF 原版 UI 复刻（IMGUI）：色板/文案/布局取自 gg-lf-github
// index.html + styles.css + src/data.js。样式缓存，避免每帧新建。
public static class GglfUi
{
    public static readonly Color Bg = Hex(0x07,0x0A,0x0B);
    public static readonly Color Panel = Hex(0x11,0x17,0x1A);
    public static readonly Color Panel2 = Hex(0x17,0x1F,0x23);
    public static readonly Color Line = Hex(0x26,0x32,0x38);
    public static readonly Color Text = Hex(0xEC,0xF0,0xF4);
    public static readonly Color Dim = Hex(0x96,0xA0,0xAE);
    public static readonly Color Plant = Hex(0x5F,0xD0,0x7A);
    public static readonly Color Human = Hex(0x62,0xA8,0xFF);
    public static readonly Color Third = Hex(0xB5,0x8C,0xFF);
    public static readonly Color Chaos = Hex(0xF2,0xC1,0x4E);
    public static readonly Color Danger = Hex(0xE0,0x5A,0x4F);
    public static Color Hex(int r,int g,int b){ return new Color(r/255f,g/255f,b/255f); }
    public static Color FactionColor(int i){ return i==0?Plant:i==1?Human:i==2?Third:Chaos; }

    private static Texture2D white;
    private static GUIStyle panel, panel2, label, dim, small, h1, h2, btn, btnPrimary, btnGhost, card, cardSel, chip, cell;
    private static bool ready;
    private static Texture2D White(){ if(white==null){ white=new Texture2D(1,1); white.SetPixel(0,0,Color.white); white.Apply(); } return white; }
    public static void Fill(Rect r, Color c){ var p=GUI.color; GUI.color=c; GUI.DrawTexture(r,White()); GUI.color=p; }
    public static void Border(Rect r, Color c, float w=1f){
        Fill(new Rect(r.x,r.y,r.width,w),c); Fill(new Rect(r.x,r.yMax-w,r.width,w),c);
        Fill(new Rect(r.x,r.y,w,r.height),c); Fill(new Rect(r.xMax-w,r.y,w,r.height),c);
    }
    public static void Box(Rect r, Color fill, Color border){ Fill(r,fill); Border(r,border); }

    private static GUIStyle Make(int size, Color color, FontStyle fs=FontStyle.Normal, TextAnchor a=TextAnchor.UpperLeft){
        var s=new GUIStyle(GUI.skin.label); s.fontSize=size; s.fontStyle=fs; s.alignment=a;
        s.normal.textColor=color; s.wordWrap=true; return s;
    }
    private static GUIStyle Btn(int size, Color fg, Color bg){
        var s=new GUIStyle(GUI.skin.button); s.fontSize=size; s.fontStyle=FontStyle.Bold;
        s.normal.textColor=fg; s.hover.textColor=fg; s.active.textColor=fg;
        // Callers paint the themed fill/border with Box/Fill first. A white
        // built-in button background here would cover that fill and the label.
        s.normal.background=null; s.hover.background=null; s.active.background=null; s.focused.background=null;
        s.hover.textColor=fg; s.active.textColor=fg;
        s.border=new RectOffset(0,0,0,0); return s;
    }
    public static void Ensure(){
        if(ready) return; ready=true;
        panel=Make(13,Text); panel2=Make(13,Text);
        label=Make(14,Text); dim=Make(12,Dim); small=Make(11,Dim);
        h1=Make(64,Text,FontStyle.Bold); h2=Make(24,Text,FontStyle.Bold);
        btn=Btn(14,Text,Panel2); btnPrimary=Btn(17,Hex(0x0B,0x22,0x0F),Plant);
        btnGhost=Btn(14,Text,Panel); card=Btn(13,Text,Panel); cardSel=Btn(13,Text,Panel2); chip=Btn(12,Text,Panel2);
        cell=Make(12,Text,FontStyle.Normal,TextAnchor.MiddleCenter);
        cell.normal.background=null; cell.hover.background=null; cell.active.background=null; cell.clipping=TextClipping.Overflow;
    }
    public static GUIStyle Label{get{Ensure();return label;}}
    public static GUIStyle DimS{get{Ensure();return dim;}}
    public static GUIStyle Small{get{Ensure();return small;}}
    public static GUIStyle H1{get{Ensure();return h1;}}
    public static GUIStyle H2{get{Ensure();return h2;}}
    public static GUIStyle BtnS{get{Ensure();return btn;}}
    public static GUIStyle Primary{get{Ensure();return btnPrimary;}}
    public static GUIStyle Ghost{get{Ensure();return btnGhost;}}
    public static GUIStyle Card{get{Ensure();return card;}}
    public static GUIStyle CardSel{get{Ensure();return cardSel;}}
    public static GUIStyle Chip{get{Ensure();return chip;}}
    public static GUIStyle Cell{get{Ensure();return cell;}}

    // 阵营符文：共生圆 / 方舟方 / 观测三角 / 混沌三形（原版 icons.js factionMark）
    public static void Sigil(Rect r, int faction){
        Color c=FactionColor(faction); float cx=r.center.x, cy=r.center.y, s=r.width*0.36f;
        if(faction==0){ Ring(cx,cy,s,c); Ring(cx,cy,s*0.62f,c); }
        else if(faction==1){ Border(new Rect(cx-s,cy-s,s*2,s*2),c,2); Border(new Rect(cx-s*0.6f,cy-s*0.6f,s*1.2f,s*1.2f),c,2); }
        else if(faction==2){ Line2(cx,cy-s,cx+s,cy+s,c); Line2(cx+s,cy+s,cx-s,cy+s,c); Line2(cx-s,cy+s,cx,cy-s,c); }
        else { Ring(cx-s*0.3f,cy+s*0.2f,s*0.7f,c); Border(new Rect(cx,cy-s,s,s),c,2); Line2(cx,cy+s,cx+s,cy,c); Line2(cx+s,cy,cx+s*0.4f,cy+s,c); }
        Fill(new Rect(cx-3,cy-3,6,6),c);
    }
    private static void Ring(float cx,float cy,float r,Color c){
        for(int i=0;i<28;i++){ float a=i/28f*Mathf.PI*2; Fill(new Rect(cx+Mathf.Cos(a)*r-1,cy+Mathf.Sin(a)*r-1,2.5f,2.5f),c); }
    }
    private static void Line2(float x1,float y1,float x2,float y2,Color c){
        int n=24; for(int i=0;i<=n;i++){ float t=i/(float)n; Fill(new Rect(Mathf.Lerp(x1,x2,t)-1,Mathf.Lerp(y1,y2,t)-1,2.5f,2.5f),c); }
    }
}
