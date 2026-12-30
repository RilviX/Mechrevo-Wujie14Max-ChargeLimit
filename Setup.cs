using System;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Windows;

namespace Dove4 {
    internal static class Setup {
        public const string Filter="*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=105] and EventData[Data[@Name='AcOnline']='true']]";
        static dynamic Connect(){
            dynamic service=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            return service;
        }
        static dynamic Definition(dynamic service){
            dynamic d=service.NewTask(0);
            d.RegistrationInfo.Description=Policy.Id;
            d.RegistrationInfo.Author="Dove4 Charge";
            d.Principal.UserId=Policy.User;
            d.Principal.LogonType=3; // InteractiveToken only
            d.Principal.RunLevel=1;
            d.Settings.MultipleInstances=2;
            d.Settings.StartWhenAvailable=false;
            d.Settings.DisallowStartIfOnBatteries=false;
            d.Settings.StopIfGoingOnBatteries=false;
            d.Settings.ExecutionTimeLimit="PT1M";
            d.Settings.WakeToRun=false;
            d.Settings.AllowDemandStart=true;
            d.Settings.Hidden=false;
            // Allow time for sign-in and for AC readings to settle after a power change.
            // Enabling either mode also starts the task immediately in Request().
            dynamic login=d.Triggers.Create(9);
            login.UserId=Policy.User;
            login.Delay="PT20S";
            dynamic plugin=d.Triggers.Create(0);
            plugin.Subscription="<QueryList><Query Id=\"0\" Path=\"System\"><Select Path=\"System\">"+Filter+"</Select></Query></QueryList>";
            plugin.Delay="PT6S";
            dynamic timer=d.Triggers.Create(1);
            timer.StartBoundary=DateTime.Now.AddMinutes(10).ToString("yyyy-MM-ddTHH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
            timer.Repetition.Interval="PT10M";
            foreach(string ids in new[]{"EventID=42 or EventID=506","EventID=107 or EventID=507"}){
                dynamic evt=d.Triggers.Create(0);
                evt.Subscription=plugin.Subscription.Replace(Filter,"*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and ("+ids+")]]");
                if(ids.Contains("107"))evt.Delay="PT5S";
            }
            dynamic action=d.Actions.Create(0);
            action.Path=Policy.Agent;
            action.Arguments="--event";
            action.WorkingDirectory=Policy.Folder;
            return d;
        }
        static dynamic Existing(dynamic folder){
            try{return folder.GetTask(Policy.TaskName);}
            catch(Exception e){if(e.HResult==unchecked((int)0x80070002))return null;throw;}
        }
        static bool OwnTask(dynamic task){
            dynamic d=task.Definition;
            return d.RegistrationInfo.Description==Policy.Id && d.Actions.Count==1 &&
                d.Actions[1].Path==Policy.Agent && d.Actions[1].Arguments=="--event";
        }
        public static int Validate(){
            try{
                dynamic s=Connect();
                dynamic d=Definition(s);
                dynamic folder=s.GetFolder(@"\");
                folder.RegisterTaskDefinition(Policy.TaskName,d,1,Policy.User,null,3,null); // TASK_VALIDATE_ONLY
                return 0;
            }catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.HResult.ToString("X8")+" "+e.Message);return 1;}
        }
        static Stream Image(){
            return Assembly.GetExecutingAssembly().GetManifestResourceStream("Dove4Agent.exe");
        }
        static string Expected(){
            using(Stream res=Image())return Policy.Hash(res);
        }
        static bool DirectoryOwned(){
            if(!Policy.SafeFolder())return false;
            if(!File.Exists(Policy.Config))return false;
            string[] cfg=File.ReadAllLines(Policy.Config);
            if(cfg.Length<2 || cfg[0]!=Policy.Id || cfg[1]!=Policy.User)return false;
            return true;
        // Removing the task clears its local state but leaves firmware thresholds intact.
        }
        static void Remove(dynamic folder,dynamic old){
            if(old!=null){
                if(!OwnTask(old) || !DirectoryOwned())throw new InvalidOperationException("同名任务不属于当前安装。");
                if(old.State==4)throw new InvalidOperationException("检查任务运行中，请稍后再试。");
                old.Enabled=false;
                folder.DeleteTask(Policy.TaskName,0);
            }
            if(!Directory.Exists(Policy.Folder))return;
            if(!DirectoryOwned())throw new InvalidOperationException("安装目录不匹配，未自动删除。");
            foreach(string file in new[]{Policy.Agent,Policy.Pending,Policy.Log,Policy.Config})if(File.Exists(file))File.Delete(file);
            Directory.Delete(Policy.Folder,false);
        }
        static int Apply(string mode){
            dynamic s=Connect();
            dynamic folder=s.GetFolder(@"\");
            dynamic old=Existing(folder);
            bool exists=Directory.Exists(Policy.Folder);
            if((old!=null && (!exists || !OwnTask(old))) || (exists && !DirectoryOwned()))return 24;
            if(mode=="off"){
                Remove(folder,old);
                return 20;
            }
            if(mode!="auto" && mode!="check")return 24;
            int rc=Firmware.Run(0);
            if((rc&~65535)!=Firmware.Read)return rc;
            int pair=rc&65535;
            if(mode=="auto" && pair!=0 && pair!=Firmware.At80 && pair!=Firmware.At100)return 7;
            if(exists && (Policy.Mode()=="blocked" || Policy.Mode()=="error"))return 26;
            if(Validate()!=0)return 25;
            if(!exists){
                Directory.CreateDirectory(Policy.Folder);
                if(!Policy.SafeFolder() || Directory.GetFileSystemEntries(Policy.Folder).Length!=0)return 24;
                try{
                    using(Stream src=Image())
                    using(var dest=File.Open(Policy.Agent,FileMode.CreateNew,FileAccess.Write,FileShare.None))src.CopyTo(dest);
                    File.WriteAllLines(Policy.Config,new[]{Policy.Id,Policy.User,"check",Expected()});
                }catch{
                    if(Policy.SafeFolder()){
                        if(File.Exists(Policy.Agent))File.Delete(Policy.Agent);
                        if(File.Exists(Policy.Config))File.Delete(Policy.Config);
                        Directory.Delete(Policy.Folder,false);
                    }
                    throw;
                }
            }
            if(exists && old!=null && File.ReadAllLines(Policy.Config)[3]=="CF7FEC1C177F711D436BA3709A1BA50C128F3038C3169A7139175DF5A61BBD6D"){
                if(old.State==4)return 23;
                var previous=File.ReadAllBytes(Policy.Agent);
                var config=File.ReadAllLines(Policy.Config);
                bool enabled=old.Enabled;
                old.Enabled=false;
                try{
                    using(Stream src=Image())
                    using(var dest=File.Open(Policy.Agent,FileMode.Create,FileAccess.Write,FileShare.None))src.CopyTo(dest);
                    using(var f=File.OpenRead(Policy.Agent))if(Policy.Hash(f)!=Expected())throw new IOException();
                    File.WriteAllLines(Policy.Config,new[]{Policy.Id,Policy.User,mode,Expected()});
                    old=folder.RegisterTaskDefinition(Policy.TaskName,Definition(s),4,Policy.User,null,3,null);
                }catch{
                    File.WriteAllBytes(Policy.Agent,previous);
                    File.WriteAllLines(Policy.Config,config);
                    old.Enabled=enabled;
                    throw;
                }
            }
            using(var f=File.OpenRead(Policy.Agent))if(Policy.Hash(f)!=Expected())return 26;
            if(old==null){
                try{old=folder.RegisterTaskDefinition(Policy.TaskName,Definition(s),2,Policy.User,null,3,null);}
                catch{if(!exists)Remove(folder,null);throw;}
            }
            if(!OwnTask(old))return 24;
            File.WriteAllLines(Policy.Config,new[]{Policy.Id,Policy.User,mode,Expected()});
            Policy.Record((mode=="auto"?"启用自动 80%":"启用只读演练")+" · "+Firmware.Explain(rc));
            old.Enabled=true;
            return mode=="auto"?22:21;
        }
        public static int Request(string mode){
            if(!Policy.Admin)return 2;
            if(mode!="auto" && mode!="off" && mode!="check")return 24;
            string text=mode=="off"?
                "移除本工具的限充检查任务、后台程序和自动记录。不会更改当前阈值。若要回到 0 / 0，请停用后拔电、完整关机并开机复查。":
                "为当前用户在 Windows 任务计划程序创建或更新 Dove4Charge-Rev02。任务以本账户的管理员权限在登录、接电、睡眠和唤醒事件及每 10 分钟检查一次，不保存密码。程序和最近 100 条记录保存在 Program Files 下的 Dove4Charge。\\n\\n"+
                (mode=="check"?"只读演练只查询电量和阈值，不写入。":"自动 80% 会在电池或外接电源供电时检查。阈值为 0 / 0 时，无需再次确认就会设置 79 / 80。仅在此机器上做过一次关机恢复验证。要取消请先选关闭。");
            if(MessageBox.Show(text.Replace("\\n","\n")+"\n\n是否继续？","Dove4 · "+(mode=="off"?"关闭并移除":mode=="check"?"启用只读演练":"启用自动 80%"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No,MessageBoxOptions.DefaultDesktopOnly)!=MessageBoxResult.Yes)return 9;
            try{
                int code=Policy.Locked(()=>Apply(mode));
                if(code==21 || code==22){
                    try{dynamic t=Existing(Connect().GetFolder(@"\"));if(t==null || !OwnTask(t))return 27;t.Run(null);}
                    catch{return 27;}
                }
                return code;
            }catch(Exception ex){
                MessageBox.Show("操作未完整执行，请核对当前状态。\n"+ex.Message,"Dove4 · 自动设置");
                return 23;
            }
        }
        public static string Explain(int code){
            switch(code){
                case 20:return "已关闭并移除自动任务，当前电池阈值未改动。";
                case 21:return "已启用只读演练。请查看自动记录。";
                case 22:return "已启用自动 80%。请查看自动记录。";
                case 23:return "操作异常，请复核任务和阈值。";
                case 24:return "存在未知目录或同名任务，已拒绝覆盖。";
                case 25:return "系统未通过计划任务校验。";
                case 26:return "自动功能暂停或版本不同。请读取核实后关闭并重新启用。";
                case 27:return "任务已配置，但首次启动失败。请检查任务状态。";
                default:return Firmware.Explain(code);
            }
        }
    }
}
