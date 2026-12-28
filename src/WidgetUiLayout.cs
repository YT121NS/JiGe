using System;
using System.Drawing;

namespace JiGe {
    internal sealed class WidgetUiLayout {
        internal const float Height=160f, RowPitch=128f;
        internal const int MaxPageDevices=6,MaxManagedDevices=12;
        internal readonly int Count, Columns, Rows;
        internal readonly bool SingleLuxury,Star,Garden;
        internal static float GardenCompactHeight(float width){return width*2f/3f-Math.Max(16f,Math.Min(36f,(width-210f)*.1f+16f));}
        internal readonly float GardenContentScale;
        internal readonly int[] RowCounts;
        internal readonly float Width, PanelHeight, Pitch, RowSpacing, DecorativeLane;
        internal WidgetUiLayout(int count,int mode,bool dense,bool showPercent=true,int gap=8,int theme=0) {
            Count=Math.Max(0,Math.Min(theme==14?4:12,count));Star=theme==13;
            if(theme==14){
                int n=Math.Max(1,Math.Min(4,Count));Columns=Count;Rows=Count==0?0:1;RowCounts=Count==0?new int[0]:new[]{Count};
                GardenContentScale=1f;Width=new[]{210f,276f,348f,414f}[n-1];PanelHeight=showPercent?Width*2f/3f:GardenCompactHeight(Width);
                Pitch=new[]{89f,91f,90f,80f}[n-1]*GardenContentScale;RowSpacing=128*GardenContentScale;DecorativeLane=0;SingleLuxury=false;
                Garden=true;return;
            }
            SingleLuxury=Count==1&&ThemeCatalog.Luxury(theme);
            float adjustment=Math.Max(0,Math.Min(24,gap))-8;
            Pitch=Star?75:(dense?94:104)+adjustment;
            if(ThemeCatalog.Ornamental(theme))Pitch=Math.Max(104,Pitch);
            RowSpacing=Star?(showPercent?91:73):(dense?116:RowPitch)+adjustment-(showPercent?0:27);
            int cols=Count;
            if(Count>0) {
                if(mode==1) cols=Count;
                else if(mode==2) cols=Count==4?2:Math.Min(Count,3);
                else if(mode==3) cols=1;
                else if(Count==4) cols=2;
                else if(Count==5 || Count==6 || Count==9) cols=3;
                else if(Count>=7) cols=4;
            }
            Columns=cols;
            Rows=cols==0?0:(Count+cols-1)/cols;
            RowCounts=new int[Rows];
            for(int row=0;row<Rows;row++) RowCounts[row]=Math.Min(cols,Count-row*cols);
            bool verticalLuxury=Count>1&&cols==1&&ThemeCatalog.Luxury(theme);
            // Reserve an explicit horizontal separator band between rows, rather than a lateral ornament lane.
            if(verticalLuxury)RowSpacing=Math.Max(showPercent?150:114,RowSpacing+22);
            DecorativeLane=Count>0&&cols==1&&ThemeCatalog.Ornamental(theme)&&!SingleLuxury&&!verticalLuxury?32:0;
            Width=Count==0?284:Star?Math.Max(228,123+cols*Pitch):36+cols*Pitch+DecorativeLane;
            PanelHeight=Height+Math.Max(0,Rows-1)*RowSpacing-(Count>0 && !showPercent?27:0)+(SingleLuxury?14:0);
        }
        internal PointF At(int i) {
            if(i<0 || i>=Count) throw new ArgumentOutOfRangeException("i");
            if(Garden){float cy=new[]{77f,102f,128f,155f}[Math.Max(1,Math.Min(4,Count))-1];return new PointF(Width/2+(i-(Count-1)/2f)*Pitch,cy*GardenContentScale-60);}
            int row=i/Columns;
            if(Star){int k=RowCounts[row];int center=108+(int)Math.Round((Width-108-14)*(i%Columns+.5)/k)+7; if(Columns>=3&&k==Columns)center=(int)(148+Pitch*(i%Columns));return new PointF(center,row*RowSpacing);} return new PointF(18+(Columns-RowCounts[row])*Pitch/2+Pitch*(i%Columns+0.5f),row*RowSpacing+(SingleLuxury?17:0));
        }
        internal static int PageCapacity(int requested,int mode,bool dense,float zoom,Size canvas,bool showPercent=true,int gap=8,int theme=0) {
            int limit=Math.Max(1,Math.Min((theme==13||theme==14)?4:MaxPageDevices,requested));
            while(limit>1) {
                var layout=new WidgetUiLayout(limit,mode,dense,showPercent,gap,theme);
                if (layout.Width*zoom<=canvas.Width && layout.PanelHeight*zoom<=canvas.Height) break;
                limit--;
            }
            return limit;
        }
    }

    internal sealed class WidgetPalette {
        internal readonly Color Top,Bottom,Edge,Text,Muted;
        internal WidgetPalette(Color top,Color bottom,Color edge,Color text,Color muted) {
            Top=top; Bottom=bottom; Edge=edge; Text=text; Muted=muted;
        }
        internal static Color FrostBase(WidgetUiPreferences ui) {
            return ui.FrostTint<0?Color.FromArgb(51,53,65):Color.FromArgb(unchecked((int)0xFF000000)|ui.FrostTint);
        }
        internal static Color FrostText(WidgetUiPreferences ui) {
            var c=FrostBase(ui);
            return c.R*.2126+c.G*.7152+c.B*.0722 < 142?Color.White:Color.FromArgb(24,39,48);
        }
        internal static WidgetPalette For(int theme) {
            switch(theme) {
            case 1: return new WidgetPalette(ThemeCatalog.C(0x333541),ThemeCatalog.C(0x17181e),ThemeCatalog.C(0x8c929e),Color.White,ThemeCatalog.C(0xc5cad2));
            case 2: return new WidgetPalette(ThemeCatalog.C(0x2b2f37),ThemeCatalog.C(0x191c23),ThemeCatalog.C(0x8797a4),Color.WhiteSmoke,ThemeCatalog.C(0xb5c1c9));
            case 3: return new WidgetPalette(ThemeCatalog.C(0x99b2cf),ThemeCatalog.C(0x30486a),ThemeCatalog.C(0xeef6ff),Color.White,ThemeCatalog.C(0xdceef5));
            case 4: return new WidgetPalette(ThemeCatalog.C(0xffffff),ThemeCatalog.C(0xe2effc),ThemeCatalog.C(0xb4c8d9),ThemeCatalog.C(0x17283c),ThemeCatalog.C(0x566f86));
            case 5: return new WidgetPalette(ThemeCatalog.C(0xffffff),ThemeCatalog.C(0xdcecf9),ThemeCatalog.C(0xfaffff),ThemeCatalog.C(0x0e263d),ThemeCatalog.C(0x50657b));
            case 6: return new WidgetPalette(ThemeCatalog.C(0x192337),ThemeCatalog.C(0x080913),ThemeCatalog.C(0x45ffef),Color.White,ThemeCatalog.C(0xc0dfe8));
            case 7: return new WidgetPalette(ThemeCatalog.C(0xe2bb85),ThemeCatalog.C(0xba854e),ThemeCatalog.C(0x73421f),ThemeCatalog.C(0x502c18),ThemeCatalog.C(0x73421f));
            case 8: return new WidgetPalette(ThemeCatalog.C(0xd2daa9),ThemeCatalog.C(0x93a779),ThemeCatalog.C(0x263c31),ThemeCatalog.C(0x263c31),ThemeCatalog.C(0x43583d));
            case 9: return new WidgetPalette(ThemeCatalog.C(0xf0ffff),ThemeCatalog.C(0xb6d9dd),ThemeCatalog.C(0x1b6291),ThemeCatalog.C(0x123d60),ThemeCatalog.C(0x365e7e));
            case 10:return new WidgetPalette(ThemeCatalog.C(0x37363a),ThemeCatalog.C(0x030405),ThemeCatalog.C(0xd8b472),ThemeCatalog.C(0xffe1a3),ThemeCatalog.C(0xe4c382));
            case 11:return new WidgetPalette(ThemeCatalog.C(0xffe7ef),ThemeCatalog.C(0xffafbf),ThemeCatalog.C(0xfff5f5),ThemeCatalog.C(0x852f50),ThemeCatalog.C(0x9f4264));
            case 13:return new WidgetPalette(ThemeCatalog.C(0x231144),ThemeCatalog.C(0x0d0826),ThemeCatalog.C(0xc780ff),ThemeCatalog.C(0xf9edff),ThemeCatalog.C(0xd9bbff));case 12:return new WidgetPalette(ThemeCatalog.C(0x127858),ThemeCatalog.C(0x002c23),ThemeCatalog.C(0xbca76a),ThemeCatalog.C(0xfff5d1),ThemeCatalog.C(0xe8dba8));
            default:return new WidgetPalette(Color.FromArgb(108,142,165),Color.FromArgb(36,58,75),Color.FromArgb(211,238,248),Color.WhiteSmoke,Color.FromArgb(204,228,238));
            }
        }

        internal static Color Progress(Reading reading,int failures,int accent,bool warningColors=true,bool colorStoredReading=false) {
            if(failures>0 || (reading.Cached && !colorStoredReading)) return Color.FromArgb(171,188,207);
            if(WidgetDevice.HasExternalPower(reading)) return Color.FromArgb(73,245,163);
            int p;
            if(warningColors && reading.Level.EndsWith("%") && int.TryParse(reading.Level.TrimEnd('%'),out p)) {
                if(p<=5) return Color.FromArgb(255,98,108);
                if(p<=10) return Color.FromArgb(255,159,67);
                if(p<=20) return Color.FromArgb(255,209,102);
            }
            if(warningColors && reading.Level=="极低") return Color.FromArgb(255,98,108);
            if(warningColors && reading.Level=="低") return Color.FromArgb(255,209,102);
            return Color.FromArgb((accent>>16)&255,(accent>>8)&255,accent&255);
        }
    }
}