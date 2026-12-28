using System;
using System.Drawing;
using System.Drawing.Drawing2D;
namespace JiGe {
 internal static partial class WidgetArt {
  static readonly WidgetUiPreferences[] StarDeviceStyles={
   new WidgetUiPreferences{WidgetTheme=13,IconStyle=0},
   new WidgetUiPreferences{WidgetTheme=13,IconStyle=1}
  };
  // The original approved pixel outline is the immutable default, including mini-mouse.
  // White solid/linear reuse the normal official glyph geometry, no new artwork.
  internal static void DrawStarEquipmentGlyph(Graphics g,int kind,int style,Rectangle bounds,bool miniMouse=false){
   style=style<0||style>2?2:style;
   if(style==2){
    if(kind==3)DrawStarControllerGlyph(g,bounds);
    else StarSkin.AssetFit(g,kind==0?(miniMouse?"mini-mouse":"mouse"):kind==1?"keyboard":"headset",bounds);
    return;
   }
   var state=g.Save();try{
    g.SmoothingMode=SmoothingMode.None;g.PixelOffsetMode=PixelOffsetMode.None;
    float k=Math.Min(bounds.Width/(kind==0?21f:kind==1?34f:kind==2?33f:36f),bounds.Height/(kind==0?28f:kind==1?23f:kind==2?29f:24f));
    string name=kind==0?"mouse":kind==1?"keyboard":kind==2?"audio":"controller";
    DrawDeviceGlyph(g,name,null,new PointF(bounds.Left+bounds.Width/2f,bounds.Top+bounds.Height/2f),k,1,StarDeviceStyles[style],StarSkin.Pale,false,style==0?(Color?)StarSkin.Bg:null);
   }finally{g.Restore(state);}
  }
  internal static void DrawStarHeaderGlyph(Graphics g,int kind,int style,int x,int y){
   if(style==2){StarSkin.Glyph(g,kind,x,y,2,StarSkin.Pale);return;}
   var bounds=new Rectangle(x,y,kind==0?16:kind==1?26:20,kind==0?22:kind==1?14:18);if(style==0)bounds.Inflate(1,1);DrawStarEquipmentGlyph(g,kind,style,bounds);
  }
 }
}
