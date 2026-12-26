using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
namespace JiGe {
 // Keep pixel artwork at its approved design coordinates while giving the real controls
 // physical bounds matching the fixed mini panel. Mouse/keyboard input uses these real bounds.
 internal static class StarMiniScale {
  sealed class Info {internal Rectangle Logical;internal float Scale;}
  static readonly ConditionalWeakTable<Control,Info> sizes=new ConditionalWeakTable<Control,Info>();
  static int Px(float n){return Math.Max(1,(int)Math.Round(n));}
  static Info InfoFor(Control c){Info i;return sizes.TryGetValue(c,out i)?i:null;}
  internal static Rectangle Bounds(Control c){var i=InfoFor(c);return i==null?c.Bounds:i.Logical;}
  internal static Size Size(Control c){var i=InfoFor(c);return i==null?c.ClientSize:i.Logical.Size;}
  static void ScaleChild(Control c,float sx,float sy){
   if(InfoFor(c)!=null)return;
   var r=c.Bounds;sizes.Add(c,new Info{Logical=r,Scale=sx});
   c.SetBounds((int)Math.Round(r.X*sx),(int)Math.Round(r.Y*sy),Px(r.Width*sx),Px(r.Height*sy));
  }
  internal static void Apply(Form form,Size target){
   if(form==null||InfoFor(form)!=null)return;
   var s=form.ClientSize;float sx=target.Width/(float)s.Width,sy=target.Height/(float)s.Height;
   sizes.Add(form,new Info{Logical=new Rectangle(Point.Empty,s),Scale=sx});
   form.SuspendLayout();foreach(Control c in form.Controls)ScaleChild(c,sx,sy);
   form.ControlAdded+=delegate(object sender,ControlEventArgs e){ScaleChild(e.Control,sx,sy);};
   form.ClientSize=target;form.ResumeLayout(false);
  }
  internal static float X(Control c){var s=Size(c);return s.Width>0?c.ClientSize.Width/(float)s.Width:1;}
  internal static float Y(Control c){var s=Size(c);return s.Height>0?c.ClientSize.Height/(float)s.Height:1;}
  sealed class Scope:IDisposable{readonly Graphics g;readonly GraphicsState saved;internal Scope(Graphics g,Control c){this.g=g;saved=g.Save();g.ScaleTransform(X(c),Y(c));g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;}public void Dispose(){g.Restore(saved);}}
  internal static IDisposable Begin(Graphics g,Control c){return new Scope(g,c);}
  internal static Rectangle Physical(Control c,Rectangle r){float x=X(c),y=Y(c);return Rectangle.FromLTRB((int)Math.Floor(r.Left*x),(int)Math.Floor(r.Top*y),(int)Math.Ceiling(r.Right*x),(int)Math.Ceiling(r.Bottom*y));}
 }
}

