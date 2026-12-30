using System;
using System.Management;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

namespace Dove4 {
    // Only the high and low threshold bytes are reported to the unelevated UI.
    internal static class Firmware {
        internal const int Read = 0x10000, Applied = 0x20000, Unconfirmed = 0x30000;
        internal const int At80=0x504F, At100=0x6463;
        const string Name="EmdAcpi_BatteryChargeRationing";
        const string Get="GetBatteryChargeRationing",Set="SetBatteryChargeRationing";
        const string Bios="WUJIE14Max_Dove4_LNL326_MR_LCD_Rev02";
        const string Board="WUJIE Series-Dove4-MRLNL";
        const string MethodHash="97B3D9E79814D9B388B24B03AB3D2DF44DE004DEC28282979C8AE262FAD59F67";
        static bool Matches() {
            using(var k=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")){
                if(k==null || !Board.Equals(k.GetValue("BaseBoardProduct")) || !Bios.Equals(k.GetValue("BIOSVersion")))return false;
            }
            using(var k=Registry.LocalMachine.OpenSubKey(@"HARDWARE\ACPI\DSDT\BDSYB_\BDSYB_\01072009"))
            using(var sha=SHA256.Create()){
                var b=k==null?null:k.GetValue("00000000") as byte[];
                if(b==null || b.Length!=164143 || BitConverter.ToUInt32(b,4)!=164143)return false;
                int sum=0;foreach(byte x in b)sum+=x;
                if((sum&255)!=0 || BitConverter.ToString(sha.ComputeHash(b,0x25CA5,0x25E5F-0x25CA5+1)).Replace("-","")!=MethodHash)return false;
            }
            using(var q=new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion,EmbeddedControllerMajorVersion,EmbeddedControllerMinorVersion FROM Win32_BIOS"))
            using(var rows=q.Get()){
                if(rows.Count!=1)return false;
                foreach(ManagementObject row in rows)using(row){
                    if(!Bios.Equals(row["SMBIOSBIOSVersion"]) || Convert.ToInt32(row["EmbeddedControllerMajorVersion"])!=1 ||
                       Convert.ToInt32(row["EmbeddedControllerMinorVersion"])!=8)return false;
                }
            }
            return true;
        }
        static bool Signature(ManagementClass c,string method,int id) {
            var m=c.Methods[method];
            return m!=null && Convert.ToInt32(m.Qualifiers["WmiMethodId"].Value)==id &&
                m.InParameters.Properties["Data"].Type==CimType.UInt64 &&
                m.OutParameters.Properties["Data"].Type==CimType.UInt64;
        }
        static ulong Invoke(ManagementObject obj,string method,ulong input) {
            using(var p=obj.GetMethodParameters(method)){
                p["Data"]=input;
                using(var result=obj.InvokeMethod(method,p,new InvokeMethodOptions{Timeout=TimeSpan.FromSeconds(8)})){
                    if(result==null || !(result["Data"] is ulong)) throw new InvalidOperationException("Data");
                    foreach(PropertyData f in result.Properties)
                        if(f.Name=="ReturnValue" && (f.Value==null || (f.Value is bool ? !(bool)f.Value : Convert.ToUInt64(f.Value)!=0)))
                            throw new InvalidOperationException("ReturnValue");
                    return (ulong)result["Data"];
                }
            }
        }
        // Bits 0-15 hold the status. Bits 16-23 and 24-31 hold the lower and upper
        // thresholds. The packed value 0x504F therefore represents 79 / 80.
        static int Decode(ulong raw){
            if((raw&0xFFFFFFFF0000FFFFUL)!=0) throw new InvalidOperationException("Status");
            return (int)((raw>>16)&0xffff);
        }
        static int Twice(Func<int> sample){
            int v=sample();Thread.Sleep(450);
            if(v!=sample()) throw new InvalidOperationException("Unstable");
            return v;
        }
        static bool Connected(bool automatic){
            var r=Power.Read();
            return Eligible(r,automatic);
        }
        static bool Eligible(Reading r,bool automatic){
            return r.AC.HasValue && (automatic || r.AC.Value) && r.Level>=0 && r.Level<=100;
        }
        static string Pair(int p){return (p&255)+" / "+((p>>8)&255);}
        static bool Confirm(int before,int target){
            return MessageBox.Show("本机为 Dove4 LCD Rev02。当前下限 / 上限为 "+Pair(before)+"。\n\n"+
                "将向原厂充电接口发送一次 "+target+"% 设置，预计读回 "+Pair(target==80?At80:At100)+"。\n"+
                "本机已观察到一次 80% 停充和一次完整关机后恢复 0 / 0。设置 100% 会产生 99 / 100，实际充满尚未验证。\n\n"+
                "请保持电源连接。是否继续？","无界 · 确认设置 "+target+"%",MessageBoxButton.YesNo,
                MessageBoxImage.Warning,MessageBoxResult.No,MessageBoxOptions.DefaultDesktopOnly)==MessageBoxResult.Yes;
        }
        // A read target (0) never reaches the setter. Never retry an uncertain write.
        static int Transaction(int target,Func<int> read,Func<bool> online,Func<int,int,bool> approve,Func<int,ulong> send,bool auto=false){
            bool attempted=false;
            try{
                if((auto && target!=80) || (target!=0 && target!=80 && target!=100))return 6;
                int before=read();
                // Zero requests a read here. Sending zero to the Rev02 setter would
                // wrap the lower threshold to 255 instead of restoring 0 / 0.
                if(target==0)return Read+before;
                int expected=target==80?At80:At100;
                if(before==expected)return Read+before;
                if(auto && before==At100)return Read+before;
                if((target==80 && before!=0 && before!=At100) || (target==100 && before!=At80))return 7;
                if(!online())return 8;
                if(!approve(before,target))return 9;
                // The user may have unplugged the laptop while the prompt was open.
                if(read()!=before || !online())return 10;
                attempted=true;
                bool accepted=false;
                try{accepted=(send(target)&0xffffUL)==0;}catch(Exception){/* Still read back; do not retry. */}
                Thread.Sleep(1200);
                int after=read();
                return (accepted && after==expected?Applied:Unconfirmed)+after;
            }catch(Exception){return attempted?12:11;}
        }
        internal static int Run(int target,Func<bool> arm=null){
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 2;
            bool acquired;
            using(var mutex=new Mutex(true,@"Local\Dove4BatteryThresholdRev02",out acquired)){
                if(!acquired)return 3;
                int stage=4;
                try{
                    if(!Matches())return 4;
                    stage=5;
                    using(var c=new ManagementClass(@"root\wmi:"+Name)){
                        c.Get();
                        if(new Guid(c.Qualifiers["guid"].Value.ToString())!=new Guid("6B40A935-7FEF-42b6-B08D-6C79B57D6C35")
                           || !Signature(c,Get,1) || !Signature(c,Set,2))return 5;
                        using(var rows=c.GetInstances()){
                            if(rows.Count!=1)return 5;
                            foreach(ManagementObject row in rows)using(row){
                                if(!true.Equals(row["Active"]))return 5;
                                bool auto=arm!=null;
                                return Transaction(target,()=>Twice(()=>Decode(Invoke(row,Get,0))),()=>Connected(auto),
                                    (before,limit)=>auto ? (before==0 && limit==80) : Confirm(before,limit),
                                    t=>{
                                        if(t!=80 && t!=100)throw new InvalidOperationException();
                                        if(auto && (t!=80 || !arm() || !Connected(true)))throw new InvalidOperationException();
                                        return Invoke(row,Set,(ulong)t);
                                    },auto);
                            }
                        }
                    }
                }catch(Exception ex){Console.Error.WriteLine(ex.Message);return stage;}
                return 5;
            }
        }
        internal static string Explain(int code){
            switch(code){
                case 2:return "未取得管理员权限。";
                case 3:return "另一次检测或设置尚未完成。";
                case 4:return "主板、BIOS、EC 或固件校验未通过。";
                case 5:return "充电接口或实例身份未通过核对。";
                case 6:return "目标值不受支持。";
                case 7:return "当前阈值不符合预期，已阻止写入。请先读取。";
                case 8:return "请接通外接电源后再设置，当前未写入。";
                case 9:return "已取消，未写入。";
                case 10:return "电源或阈值已变化，未写入。";
                case 11:return "无法稳定读取初始阈值，未写入。";
                case 12:return "已尝试写入，读回失败。请只读取核查，勿重复设置。";
            }
            int kind=code&~65535;
            if(kind==Read || kind==Applied || kind==Unconfirmed)
                return (kind==Read?"仅查询，未写入":kind==Applied?"写入后两次读回一致":"结果异常，勿重复写入")+" · 下限 / 上限  "+Pair(code);
            return "进程未正常返回。请只读取核查，勿重复设置。";
        }
        internal static void Test(){
            var dc=new Reading{AC=false,Level=94};
            if(!Eligible(dc,true)||Eligible(dc,false)||Eligible(new Reading{Level=94},true)||Eligible(new Reading{AC=false},true))throw new Exception("Power guard");
            if(Decode(0x504f0000)!=At80 || Decode(0x64630000)!=At100 || Decode(0xff0000)!=255)throw new Exception("Decode");
            bool rejected=false;
            try{Decode(2);}catch(InvalidOperationException){rejected=true;}
            if(!rejected)throw new Exception("Status");
            int checks=0;
            Action<int,int,int,bool,bool,int,int,int> check=(from,to,after,ac,yes,expected,count,scenario)=>{
                int reads=0,writes=0;
                int got=Transaction(to,()=>{reads++;
                    if(scenario==1 && reads==2)return 44;
                    if(scenario==2 && writes!=0)throw new Exception();
                    return writes==0?from:after;},()=>ac,(x,y)=>yes,z=>{writes++;if(scenario==3)throw new Exception();return scenario==4?2UL:0UL;});
                if(got!=expected || count!=writes)throw new Exception("Case "+checks+" "+got);
                checks++;
            };
            check(0,0,0,false,false,Read,0,0);
            check(0,80,At80,false,true,8,0,0);
            check(0,80,At80,true,false,9,0,0);
            check(At80,80,At80,true,true,Read+At80,0,0);
            check(0,100,At100,true,true,7,0,0);
            check(255,80,At80,true,true,7,0,0);
            check(0,79,0,true,true,6,0,0);
            check(0,80,At80,true,true,10,0,1);
            check(0,80,At80,true,true,Applied+At80,1,0);
            check(At80,100,At100,true,true,Applied+At100,1,0);
            check(0,80,0,true,true,Unconfirmed,1,0);
            check(0,80,0,true,true,12,1,2);
            check(0,80,At80,true,true,Unconfirmed+At80,1,3);
            check(0,80,At80,true,true,Unconfirmed+At80,1,4);
            foreach(int p in new[]{0,At80,At100,255,0x5000,0xffff}){
                foreach(bool ac in new[]{false,true}){
                    int n=0;
                    int rc=Transaction(80,()=>n==0?p:At80,()=>ac,(a,b)=>true,t=>{n++;return 0;},true);
                    if(n!=((p==0 && ac)?1:0) || (n==1 && rc!=Applied+At80))throw new Exception("Automatic guard");
                    checks++;
                }
            }
            if(Transaction(100,()=>At80,()=>true,(a,b)=>true,t=>0,true)!=6)throw new Exception("Automatic target");
            Console.WriteLine("Simulated transactions: "+(checks+1)+" passed.");
        }
    }
}
