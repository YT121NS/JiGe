using System;
using System.Drawing;
namespace JiGe {
 // A physical press is classified once, on DOWN. A press begun during animation
 // cannot become eligible on UP, even if the animation completed while held.
 internal sealed class StarRocketInput {
  internal bool Held{get;private set;} bool eligible,moved; Point origin;
  internal bool Down(bool hit,bool busy,bool doubleClick,Point screen){if(!hit)return false;Held=true;eligible=!busy&&!doubleClick;moved=false;origin=screen;return true;}
  internal bool Move(Point screen,int threshold){if(!Held)return false;if(Math.Abs(screen.X-origin.X)>threshold||Math.Abs(screen.Y-origin.Y)>threshold)moved=true;return true;}
  internal bool Up(bool hit,bool busy,Point screen,int threshold,out bool launch){launch=false;if(!Held)return false;Move(screen,threshold);launch=eligible&&!moved&&hit&&!busy;Cancel();return true;}
  internal void Cancel(){Held=eligible=moved=false;}
 }
}