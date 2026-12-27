using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading;
using System.Diagnostics;

namespace Dove4 {
    static class Policy {
        public const string TaskName="Dove4Charge-Rev02";
        public const string Id="Dove4Charge/Rev02/v2";
        public static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Dove4Charge");
        public static readonly string Agent=Path.Combine(Folder,"Dove4Agent.exe");
        public static readonly string Config=Path.Combine(Folder,"Mode.txt");
        public static readonly string Pending=Path.Combine(Folder,"Pending.txt");
        public static readonly string Log=Path.Combine(Folder,"Events.txt");
        public static string User { get {return WindowsIdentity.GetCurrent().User.Value;} }
        public static bool Admin {get{return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);}}
        public static string Hash(Stream stream){
            using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
        }
        public static bool Linked(string path){
            return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;
        }
        public static bool SafeFolder(){
            if(!Directory.Exists(Folder) || Linked(Folder))return false;
            foreach(string f in Directory.GetFileSystemEntries(Folder)){
                if((f!=Agent && f!=Config && f!=Log && f!=Pending) || Linked(f) || Directory.Exists(f))return false;
            }
            return true;
        }
        // Mode.txt records the format ID, user SID, requested mode and agent hash.
        // A pending write takes precedence over a valid mode until the user investigates.
        public static string Mode(){
            if(!Directory.Exists(Folder))return "off";
            if(!SafeFolder() || !File.Exists(Agent) || !File.Exists(Config))return "error";
            string[] config=File.ReadAllLines(Config);
            if(config.Length!=4 || config[0]!=Id || config[1]!=User || (config[2]!="check" && config[2]!="auto"))return "error";
            using(var f=File.OpenRead(Agent))if(Hash(f)!=config[3])return "error";
            if(File.Exists(Pending))return "blocked";
            return config[2];
        }
        public static void Record(string entry){
            string line=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+entry;
            var old=File.Exists(Log)?File.ReadAllLines(Log):new string[0];
            File.WriteAllLines(Log,old.Skip(Math.Max(0,old.Length-99)).Concat(new[]{line}),Encoding.UTF8);
        }
        public static int Locked(Func<int> body){
            bool owned;
            using(var m=new Mutex(true,@"Local\Dove4DailyAutoMgmtV2",out owned)){
                if(!owned)return 3;
                try{return body();}finally{m.ReleaseMutex();}
            }
        }
    }
}
