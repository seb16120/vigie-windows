// Identification locale des fenêtres. Pas de parcours du disque ni de lecture des onglets.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VeilleExplorateur {
sealed class Browser {
    internal readonly string Name,Exe,WindowClass;
    internal const string Chromium="Chrome_WidgetWin_1",Mozilla="MozillaWindowClass";
    static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
    static readonly Dictionary<string,Browser> images=new Dictionary<string,Browser>(CI);
    static readonly Dictionary<string,string> apps=new Dictionary<string,string>(CI);
    Browser(string name,string relative,string windowClass=Chromium){
        Name=name;Exe=Path.GetFileName(relative);WindowClass=windowClass;
        // Les événements Windows ne distinguent pas toujours les deux éditions d'Opera.
        apps[Exe]=Exe=="opera.exe"?"Opera / Opera GX":name;
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),local,
            String.IsNullOrEmpty(local)?null:Path.Combine(local,"Programs")})
            if(!String.IsNullOrEmpty(root))images[Path.Combine(root,relative)]=this;
    }
    static Browser(){
        new Browser("Microsoft Edge",@"Microsoft\Edge\Application\msedge.exe");
        new Browser("Google Chrome",@"Google\Chrome\Application\chrome.exe");
        new Browser("Mozilla Firefox",@"Mozilla Firefox\firefox.exe",Mozilla);
        new Browser("Brave",@"BraveSoftware\Brave-Browser\Application\brave.exe");
        new Browser("Vivaldi",@"Vivaldi\Application\vivaldi.exe");
        new Browser("Opera",@"Opera\opera.exe");
        new Browser("Opera GX",@"Opera GX\opera.exe");
        new Browser("Avast Secure Browser",@"AVAST Software\Browser\Application\AvastBrowser.exe");
    }
    internal static string NameFor(string exe){
        string name;return exe!=null&&apps.TryGetValue(exe,out name)?name:null;
    }
    internal static Browser Identify(string path){
        Browser browser;
        if(String.IsNullOrEmpty(path))return null;
        if(images.TryGetValue(path,out browser))return browser;
        // Opera peut exécuter le binaire depuis le sous-dossier de sa version.
        if(!path.EndsWith(@"\opera.exe",StringComparison.OrdinalIgnoreCase))return null;
        string dir=Path.GetDirectoryName(path);
        Version version;
        if(!Version.TryParse(Path.GetFileName(dir),out version))return null;
        string parent=Path.GetDirectoryName(dir);
        return parent!=null&&images.TryGetValue(Path.Combine(parent,"opera.exe"),out browser)?browser:null;
    }
    internal static bool MainClass(string cls){return cls==Chromium||cls==Mozilla;}
}

// Conserver l'identité de la fenêtre propriétaire, jamais son titre.
sealed class BrowserOwner {
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,uint command);
    const uint GW_OWNER=4;
    internal IntPtr H;
    internal int Id;
    internal uint Tid;
    internal long Born;
    internal Browser App;
    internal string Key{get{return H+"-"+Id+"-"+Tid+"-"+Born;}}
    internal static BrowserOwner Resolve(IntPtr h,int id,uint tid,long born,int session,string path,string cls){
        var browser=Browser.Identify(path);
        if(h==IntPtr.Zero||id<=0||tid==0||born<=0||session!=Win.Session||browser==null||cls!=browser.WindowClass)return null;
        return new BrowserOwner{H=h,Id=id,Tid=tid,Born=born,App=browser};
    }
    internal static BrowserOwner Read(IntPtr dialog){
        try{
            IntPtr h=GetWindow(dialog,GW_OWNER);
            if(h==IntPtr.Zero||h==dialog)return null;
            int id;uint tid=Win.GetWindowThreadProcessId(h,out id);
            if(id<=0||tid==0)return null;
            using(var p=Process.GetProcessById(id)){
                var owner=Resolve(h,id,tid,p.StartTime.ToFileTimeUtc(),p.SessionId,p.MainModule.FileName,Win.Class(h));
                int current;
                if(owner!=null&&!p.HasExited&&GetWindow(dialog,GW_OWNER)==h&&
                    Win.GetWindowThreadProcessId(h,out current)==tid&&current==id)return owner;
            }
        }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        return null;
    }
}

sealed class BrowserWindow {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int GetWindowText(IntPtr h,StringBuilder text,int capacity);
    internal readonly Browser App;
    internal readonly BrowserOwner Owner;
    internal readonly bool Dialog,SaveAs;
    internal readonly string Role;
    BrowserWindow(Browser app,bool dialog,bool save,BrowserOwner owner){
        App=app;Dialog=dialog;SaveAs=save;Owner=owner;
        string type=save?"Enregistrer sous":"Dialogue";
        Role=!dialog?app.Name:owner!=null?type+" • "+app.Name:
            type+" • propriétaire non confirmé (processus "+app.Name+")";
    }
    internal static bool SaveCaption(string caption){
        string text=caption.Trim().TrimEnd('.','…').TrimEnd();
        return new[]{"Enregistrer sous","Enregistrer le fichier sous","Enregistrer l’image sous",
            "Enregistrer l'image sous","Save As","Save Image As","Save File As"}.Contains(text,StringComparer.OrdinalIgnoreCase);
    }
    internal static BrowserWindow Classify(Browser host,string cls,BrowserOwner owner,bool save){
        if(cls!="#32770")return host!=null&&host.WindowClass==cls?new BrowserWindow(host,false,false,null):null;
        if(host==null&&owner==null)return null;
        if(host!=null&&owner!=null&&owner.App!=host)owner=null;
        return new BrowserWindow(host??owner.App,true,save,owner);
    }
    internal static BrowserWindow Read(IntPtr h,string path,string cls){
        var host=Browser.Identify(path);
        if(cls!="#32770")return Classify(host,cls,null,false);
        bool shell=Win.IsExplorer(path)||String.Equals(path,Path.Combine(Environment.SystemDirectory,"dllhost.exe"),StringComparison.OrdinalIgnoreCase);
        if(host==null&&!shell)return null;
        var owner=BrowserOwner.Read(h);
        if(host==null&&owner==null)return null;
        // Seulement la légende du dialogue natif. Aucun champ de saisie.
        var text=new StringBuilder(80);
        int n=GetWindowText(h,text,text.Capacity);
        return Classify(host,cls,owner,n>0&&n<text.Capacity-1&&SaveCaption(text.ToString()));
    }
    internal bool EdgeCandidate(int pid,long born,BrowserOwner current){
        return Dialog&&App.Exe=="msedge.exe"&&Owner!=null&&Owner.Id!=pid&&Owner.Born<=born&&
            current!=null&&current.App==App&&current.Key==Owner.Key;
    }
    internal static void FillMenu(ToolStripMenuItem menu,IEnumerable<Watch> windows,string unavailable=null){
        while(menu.DropDownItems.Count>0)menu.DropDownItems[0].Dispose();
        var rows=windows.Where(w=>w.Web!=null).GroupBy(w=>w.Web.Role).OrderBy(g=>g.Key).ToList();
        foreach(var row in rows){
            int count=row.Count();
            string unit=row.First().Web.Dialog?"":" fenêtre"+(count==1?"":"s");
            menu.DropDownItems.Add(new ToolStripLabel(row.Key+"  ·  "+count+unit){TextAlign=System.Drawing.ContentAlignment.MiddleLeft});
        }
        menu.Enabled=rows.Count>0;
        var names=rows.Select(g=>g.First().Web.App.Name).Distinct().OrderBy(n=>n).ToList();
        menu.Text="Navigateurs • "+(unavailable??(rows.Count==0?"aucune fenêtre reconnue":
            names.Count>1?names.Count+" détectés":names[0]));
    }
}
}
