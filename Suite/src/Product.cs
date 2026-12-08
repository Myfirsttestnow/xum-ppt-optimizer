using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace XumPptOptimizer
{
    public static class Product
    {
        public const string Name="Xum PPT Optimizer";
        public const string Publisher="XumWorks";
        public const string Executable="XumPPTOptimizer.exe";
        public const string InstallationMarker="xum-installed.txt";
        public const string InstallationId="C4DDFAD5-772E-4607-B3B5-4F5E99EF07DF";
        public const string Repository="Myfirsttestnow/xum-ppt-optimizer";
        public const string GitHubUrl="https://github.com/"+Repository;
        public const string ReleasesApi="https://api.github.com/repos/"+Repository+"/releases/latest";
        public const string WhatsApp="https://wa.me/5511987614884?text=Ol%C3%A1%2C%20tenho%20uma%20d%C3%BAvida%20sobre%20o%20Xum%20PPT%20Optimizer.";
        public static string Version {get{return BuildVersion.Value;}}
        public static bool IsInstalled(string folder)
        {try{return File.ReadAllText(Path.Combine(folder,InstallationMarker)).Trim()==InstallationId;}catch{return false;}}
        public static string SettingsFolder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XumWorks","PPTOptimizer");}}
        public static string UpdateStateFolder(string folder,bool installed)
        {
            string canonical=Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant();
            using(var hash=SHA256.Create())return Path.Combine(SettingsFolder,(installed?"installed-":"portable-")+BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(canonical))).Replace("-","").Substring(0,24));
        }
        public static Image LoadLogo(){using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Xum.Brand.png")){if(s==null)return null;using(var image=Image.FromStream(s))return new Bitmap(image);}}
        public static Icon LoadIcon(){using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Xum.App.ico")){return s==null?null:new Icon(s);}}
    }
}
