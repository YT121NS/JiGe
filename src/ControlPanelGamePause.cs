using System;
using System.Linq;
using System.Windows.Forms;
namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        bool gameBackgroundPaused, resumeGameWatcher, resumeGameMaterial, resumeGameWarm, resumeGameMeter;
        internal bool GameBackgroundPaused {get{return gameBackgroundPaused;}}
        internal void SetGameBackgroundPause(bool paused) {
            if(stopping || IsDisposed || paused==gameBackgroundPaused)return;
            gameBackgroundPaused=paused;
            if(paused) {
                // No cancellation of an explicit audio action or DPI service;
                // only recurring, not currently visible UI work is suspended.
                resumeGameWatcher=watcher.Enabled;watcher.Stop();
                resumeGameMaterial=controlMaterialTimer.Enabled;controlMaterialTimer.Stop();navigationProjectionTimer.Stop();ResetNavigationPointer();
                resumeGameWarm=themeWarmTimer.Enabled;themeWarmTimer.Stop();
                resumeGameMeter=meterTimer!=null&&meterTimer.Enabled;if(meterTimer!=null)meterTimer.Stop();
                if(navMotionTimer.Enabled){navMotionTimer.Stop();navPill=navTo;}
                if(pageMotionTimer.Enabled)EndPageMotion();
            }else{
                if(resumeGameWatcher)watcher.Start();
                if(resumeGameMaterial)controlMaterialTimer.Start();
                if(resumeGameWarm&&themeThumbCache.Any(b=>b==null))themeWarmTimer.Start();
                if(resumeGameMeter&&meterTimer!=null)meterTimer.Start();
                if(!navPill.IsEmpty){UpdateNavFrame();rail.Invalidate(true);}
                nextBackdropCapture=DateTime.UtcNow;RequestNavigationMotion();
            }
        }
    }
}
