using System;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        internal static bool SetDeviceReminder(UiNotificationOptions options,string id,int mode) {
            if(options==null || String.IsNullOrWhiteSpace(id) || mode<0 || mode>2)return false;
            string key=UiBatterySample.KeyFor(id);
            if(mode==0) {options.Rules.Remove(key);return true;}
            UiDeviceNotificationRule rule;
            if(!options.Rules.TryGetValue(key,out rule)) {
                if(options.Rules.Count>=64)return false;
                rule=new UiDeviceNotificationRule {Low=options.Low,Warning=options.Warning,Critical=options.Critical};
                options.Rules[key]=rule;
            }
            rule.Enabled=mode==1;
            return true;
        }
        void AddDetailReminder(ControlDevice d,int y) {
            var options=testMode?new UiNotificationOptions():UiNotificationOptions.Load();
            UiDeviceNotificationRule rule;
            int value=!options.Rules.TryGetValue(UiBatterySample.KeyFor(d.Id),out rule)?0:rule.Enabled?1:2;
            var card=Card(y,84);
            // This is a three-state field, not a binary switch. Use the same
            // visible liquid-glass dropdown as the rest of the settings.
            PanelChoice choice=null;
            bool restoring=false;
            choice=Choice(card,new[]{"跟随全局","开启","关闭"},value,selected=>{
                if(restoring || testMode)return;
                var latest=UiNotificationOptions.Load();
                if(!SetDeviceReminder(latest,d.Id,selected) || !latest.Save()) {
                    restoring=true;
                    try {choice.SelectedIndex=value;} finally {restoring=false;}
                    message.Text="无法保存这台设备的提醒设置。";
                    return;
                }
                value=selected;message.Text="此设备的提醒设置已保存。";
            },0,24,124);
            choice.FieldName=choice.AccessibleName="此设备的电量提醒";
            PlaceRight(card,choice,24,124);
            DetailActionText(card,"电量提醒","沿用全局规则，或仅为这台设备开启或关闭提醒。",choice);
        }
    }
}