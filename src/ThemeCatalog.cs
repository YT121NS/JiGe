using System;
using System.Drawing;

namespace JiGe {
    // Stable persisted numeric IDs: never reorder the catalogue.
    internal static class ThemeCatalog {
        internal const int Count=14,MaxTheme=Count-1; internal static readonly int[][] GalleryGroups={new[]{4,0,1,2},new[]{3,5,6,7,8,9,11},new[]{10,12}}; internal static readonly int[][] AppearanceGroups={new[]{4,0,1,2},new[]{3,5,6,7,8,9,11,13},new[]{10,12}};
        internal static readonly string[] Names={"轻透磨砂","极简磨砂","极简透明","液态玻璃","Windows 11 风格","白透玻璃","霓虹电竞","原木雕刻","复古液晶","青瓷远山","黑冰糖","蜜桃软糖","赌桌绿","星旅像素"};
        internal static readonly int[] DefaultAccents={0x80FFCA,0xf0f4fa,0xffffff,0x80ffda,0x0067c0,0x007b64,0x45ffef,0x73421f,0x263c31,0x1b6291,0xefcd85,0xe75d85,0xf7d58b,0x55f6ff};
        static readonly int[] chargeAccents={0x66ffbe,0x75ffc5,0x63ffbb,0x83ffd5,0x00956b,0x008e72,0x58ffbd,0x684024,0x263c31,0x008277,0xf7d58b,0xed5d91,0xf7d58b,0x55f6ff};
        static readonly int[] on={0xffffff,0xffffff,0xffffff,0xffffff,0x17283c,0x0e263d,0xffffff,0x502c18,0x263c31,0x123d60,0xffe1a3,0x852f50,0xfff5d1,0xf9edff};
        static readonly int[] cut={0x203756,0x333541,0x33405a,0x303f66,0xf3f6fc,0xeff9ff,0x101528,0xe2bb85,0xadbf87,0xf0ffff,0x15171b,0xffebec,0x074837,0x231144};
        internal static bool IsValid(int id){return id>=0&&id<Count;}
        internal static int Normalize(int id){return IsValid(id)?id:0;}
        internal static string Name(int id){return Names[Normalize(id)];}
        internal static int Accent(int id){return DefaultAccents[Normalize(id)];}
        internal static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
        internal static bool Luxury(int id){return id==10||id==12;}
        internal static bool Ornamental(int id){return id==9||id==10||id==12;}
        static readonly float[] defaultCorners={26.7f,19.3f,0,32.7f,10.7f,25.3f,1f,21.3f,12f,24.7f,18f,34.7f,18f,6f};
        internal static float CornerRadius(WidgetUiPreferences ui){return ui.CornerRadius==24?defaultCorners[Normalize(ui.WidgetTheme)]:ui.CornerRadius;}
        internal static bool Adaptive(int id){return id==2||id==3||id==5;}
        internal static bool SamplesBackdrop(int id){return id==0||Adaptive(id);}
        internal static Color Foreground(WidgetUiPreferences ui,Color sampled) {
            if(ui.LocalSkin!=null)return C(ui.LocalSkin.Ink);
            if(ui.WidgetTheme==0)return Color.White;
            if(ui.WidgetTheme==1)return WidgetPalette.FrostText(ui);
            if(ui.WidgetTheme==3||ui.WidgetTheme==5)return sampled.IsEmpty?Color.White:sampled;
            return Adaptive(ui.WidgetTheme)&&!sampled.IsEmpty?sampled:C(on[Normalize(ui.WidgetTheme)]);
        }
        internal static Color GlyphInk(WidgetUiPreferences ui,Color face, bool adaptive){
            if(adaptive&&Adaptive(ui.WidgetTheme))return Blend(C(0x193149),C(0xedf4f9),Math.Max(0,Math.Min(1,(255-face.R)/227f)));
            if(ui.WidgetTheme==1&&WidgetPalette.FrostText(ui)!=Color.White)return C(0xedf4f9);
            return C(cut[Normalize(ui.WidgetTheme)]);
        }
        internal static Color ChargeColor(int id){return C(chargeAccents[Normalize(id)]);}
        internal static float Stroke(WidgetUiPreferences ui){
            switch(ui.WidgetTheme){
            case 1:return Math.Max(1f,ui.RingWidth);
            case 2:return ui.RingWidth;
            case 8:return ui.RingWidth+4;
            case 9:return ui.RingWidth;
            case 10:case 12:return Math.Max(1,ui.RingWidth-1.3f);
            default:return ui.RingWidth+(ui.WidgetTheme==0?1.8f:1.6f);
            }
        }
        internal static Color Blend(Color a,Color b,float p) {
            p=Math.Max(0,Math.Min(1,p));
            return Color.FromArgb((int)(a.R+(b.R-a.R)*p+.5f),(int)(a.G+(b.G-a.G)*p+.5f),(int)(a.B+(b.B-a.B)*p+.5f));
        }
        internal static Color DeviceAccent(WidgetUiPreferences ui,int globalIndex=-1,string kind=null) {
            if(Luxury(ui.WidgetTheme))return C(Accent(ui.WidgetTheme));
            if(ui.WidgetTheme==6&&ui.Accent==DefaultAccents[6]&&
                (globalIndex>=0?globalIndex%2==1:kind=="keyboard"))return C(0xff57c3);
            return C(ui.Accent);
        }
        internal static Color Ring(Reading reading,int failures,WidgetUiPreferences ui,bool stored,string kind,float powerAlpha,int globalIndex=-1){
            // All stored/cached readings use the same true neutral grey, not a blue replacement.
            // The legacy stored parameter remains for binary/source compatibility of callers.
            if(failures>0||reading.Cached)return C(0x929292);
            int n;
            Color normal=DeviceAccent(ui,globalIndex,kind);
            if(ui.UseWarningColors) {
                if(reading.Level=="极低" || (reading.Level.EndsWith("%")&&Int32.TryParse(reading.Level.TrimEnd('%'),out n)&&n<=5))normal=C(0xff626c);
                else if(reading.Level.EndsWith("%")&&Int32.TryParse(reading.Level.TrimEnd('%'),out n)&&n<=10)normal=C(0xff9f43);
                else if(reading.Level=="低"||(reading.Level.EndsWith("%")&&Int32.TryParse(reading.Level.TrimEnd('%'),out n)&&n<=20))normal=C(0xffd166);
            }
            if(ui.WidgetTheme==1&&WidgetPalette.FrostText(ui)!=Color.White)
                normal=Color.FromArgb((int)(normal.R*.56),(int)(normal.G*.62),(int)(normal.B*.58));
            return Blend(normal,ui.LocalSkin==null?ChargeColor(ui.WidgetTheme):C(ui.LocalSkin.Charge),powerAlpha);
        }
    }
}

