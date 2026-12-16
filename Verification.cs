using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
namespace VeilleExplorateur {
class Verification {
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static void CheckSchedule(string dir){
        Directory.CreateDirectory(dir);
        File.WriteAllLines(Path.Combine(dir,"Preferences.txt"),new[]{"validation","sans-rapports"});
        var utc=DateTime.UtcNow;
        var up=TimeSpan.FromHours(6);
        var manual=new SearchPlan(SearchMode.Manual);
        var boot=new SearchPlan(SearchMode.Windows);
        var launch=new SearchPlan(SearchMode.Launch);
        Check(!manual.Due(utc,DateTime.MinValue,false,up),"Mode manuel");
        Check(boot.Due(utc,utc.AddHours(-7),false,up)&&!boot.Due(utc,utc.AddHours(-5),false,up),"Redémarrage et relance distincts");
        Check(launch.Due(utc,utc.AddMinutes(-1),false,up)&&!launch.Due(utc,utc,true,up),"Une fois par lancement");
        Check(SearchPlan.Read(new[]{"recherche=Manual,0,9"}).Mode==SearchMode.Manual,"Repli manuel");
        foreach(var mode in new[]{manual,boot,launch})Check(SearchPlan.Read(new[]{mode.Encode()}).Mode==mode.Mode,"Persistance du mode");
        for(int unit=0;unit<3;unit++){
            int max=new[]{59,23,365}[unit];
            var p=new SearchPlan(SearchMode.Interval,max,unit);
            var span=new[]{TimeSpan.FromMinutes(59),TimeSpan.FromHours(23),TimeSpan.FromDays(365)}[unit];
            Check(SearchPlan.Read(new[]{p.Encode()}).Delay==span,"Maximum conservé "+unit);
            Check(SearchPlan.Read(new[]{"recherche=Interval,999,"+unit}).Delay==span,"Ancienne valeur "+unit);
            Check(new SearchPlan(SearchMode.Interval,1,unit).Amount==1,"Minimum "+unit);
            foreach(int value in new[]{0,max+1}){
                try{new SearchPlan(SearchMode.Interval,value,unit);throw new Exception("Valeur hors limites acceptée");}
                catch(ArgumentOutOfRangeException){}
            }
            Check(!p.Due(utc,utc-span+TimeSpan.FromSeconds(1),false,up)&&p.Due(utc,utc-span,false,up),"Intervalle "+unit);
        }
        using(var g=new Games(dir,Console.WriteLine)){
            Check(!g.Auto&&!g.Reports&&g.Plan.Delay==TimeSpan.FromMinutes(30),"Migration 1.6.0");
            g.Discover(19999);Check(g.Scanning==null,"Délai initial");
            g.Live[123]=new GameState();g.Discover(30000);Check(g.Scanning==null,"Report en jeu");
            g.Live.Clear();g.Options(false,false,manual);g.Discover(31000);Check(g.Scanning==null,"Pas de scan manuel implicite");
            g.Scanning=System.Threading.Tasks.Task.FromResult(new Library(dir,new string[0]));
            g.Discover(32000);
            g.Preferences(()=>false,form=>{
                Open(form);
                var mode=(ComboBox)form.Controls["Mode"];
                var n=form.Controls.OfType<NumericUpDown>().Single();
                var u=(ComboBox)form.Controls["Unite"];
                Check(!n.Enabled&&!u.Enabled,"Sélecteurs inactifs");
                mode.SelectedIndex=0;
                Check(n.Minimum==1&&n.Maximum==59,"Plage minutes");
                n.Value=59;int revision=g.Revision;u.SelectedIndex=1;
                Check(n.Maximum==23&&n.Value==23&&g.Plan.Delay==TimeSpan.FromHours(23)&&g.Revision==revision+1,"Passage aux heures");
                u.SelectedIndex=2;n.Value=365;
                Check(n.Maximum==365&&g.Plan.Delay==TimeSpan.FromDays(365),"Plage jours");
                u.SelectedIndex=0;Check(n.Value==59&&g.Plan.Delay==TimeSpan.FromMinutes(59),"Retour aux minutes");
                n.Value=2;u.SelectedIndex=2;
                Check(n.Enabled&&g.Plan.Delay==TimeSpan.FromDays(2),"Réglage graphique");
                form.Controls.OfType<CheckBox>().First().Checked=true;
                using(var b=new Bitmap(form.Width,form.Height)){
                    form.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                    b.Save(Path.Combine(dir,"Frequence.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                form.Close();
            });
        }
        using(var g=new Games(dir,Console.WriteLine)){
            Check(g.Auto&&!g.Reports&&g.Plan.Delay==TimeSpan.FromDays(2)&&g.LastSearch>=utc,"Relecture");
            g.Discover(40000);Check(g.Scanning==null,"Échéance conservée après relance");
        }
        Console.WriteLine("OK 1.6.2 - limites 59/23/365, migration, modes, changement d’unité, persistance, report en jeu et interface.");
    }
    static void Check16(string dir){
        Directory.CreateDirectory(dir);
        string lib=Path.Combine(dir,"Steam"),steam=Path.Combine(lib,"steamapps");
        var root=Path.Combine(steam,"common","Essai");
        Directory.CreateDirectory(root);
        string file=Path.Combine(steam,"appmanifest_42.acf");
        File.WriteAllText(file,"\"StateFlags\" \"4\"\n\"installdir\" \"Essai\"\n\"name\" \"Essai Demo\"");
        File.WriteAllText(Path.Combine(root,"dxwebsetup.exe"),"ignored test data");
        var bad=new Library(dir,new string[0]);bad.Steam(lib);Check(bad.Items.Count==0,"Installateur DirectX");
        File.WriteAllText(Path.Combine(root,"Essai.exe"),"test data");
        var scan=new Library(dir,new string[0]);scan.Steam(lib);Check(scan.Items.Count==1,"Découverte");
        using(var g=new Games(dir,Console.WriteLine)){
            Check(g.Auto&&g.Reports,"Valeurs par défaut");
            g.Options(false,true);
            g.Scanning=System.Threading.Tasks.Task.FromResult(scan);g.Discover(10);
            Check(g.Pending.Count==1&&g.Count==0,"Validation manuelle");
            g.Include(g.Pending.ToList());Check(g.Count==1&&g.KindOf("essai.exe")=="Démo","Ajout validé");
            var ev=new GameEvent{App="Essai.exe",Kind=GameEvent.Crash,Record=60,Source="Windows 1001",At=DateTime.UtcNow};
            g.Add(ev);
            var main=new GameEvent{App="Essai.exe",Kind=GameEvent.Crash,Record=61,Source="Windows 1000",At=ev.At.AddSeconds(1),Module="simulation.dll",Code="0xC0000005"};
            g.Add(main);
            var saved=Directory.GetFiles(g.ReportDir,"*.md");
            Check(saved.Length==1&&File.ReadAllText(saved[0]).Contains("simulation.dll")&&!File.ReadAllText(saved[0]).Contains(dir),"Fusion et confidentialité");
            g.Options(false,false);
            g.Add(new GameEvent{App="Essai.exe",Kind=GameEvent.Hang,Source="Windows 1002",Record=62,At=DateTime.UtcNow});
            Check(Directory.GetFiles(g.ReportDir,"*.md").Length==1,"Rapports désactivés");
            g.Configure(g.Names,true,true,null,new System.Collections.Generic.Dictionary<string,string>{{g.Label("Essai.exe"),"Playtest"}});
            using(var f=new GameView(g,delegate{},delegate{return false;})){
                Open(f);var table=f.Controls[0].Controls.OfType<ListView>().Single();
                Check(table.Columns.Count==6&&table.Items[0].SubItems[5].Text=="Playtest","Sixième colonne");
                var categories=f.Controls[0].Controls.OfType<FlowLayoutPanel>().SelectMany(p=>p.Controls.OfType<ComboBox>()).Last();
                categories.SelectedItem="Démo";Check(table.Items.Count==0,"Filtre catégorie");f.Close();
            }
        }
        using(var g=new Games(dir,Console.WriteLine)){
            Check(!g.Auto&&!g.Reports&&g.Count==1&&g.KindOf("Essai.exe")=="Playtest","Relecture");
            var again=new Library(dir,g.Names);again.Steam(lib);Check(again.Items.Count==0,"Anti-doublon");
            g.Options(true,true);
            var b=Path.Combine(dir,"Second");Directory.CreateDirectory(b);
            File.WriteAllText(Path.Combine(b,"Second.exe"),"test data");
            again.Consider("Test","Second",b);g.Scanning=System.Threading.Tasks.Task.FromResult(again);
            g.Discover(100);Check(g.Count==2&&g.Tracks("Second.exe")&&g.KindOf("Essai.exe")=="Playtest","Auto et préférences conservées");
            g.ShellDelay("Boîte Edge","Simulation → attente [test.dll]");
            g.Poll(200);
            Check(Directory.GetFiles(g.ReportDir,"*.md").Any(x=>File.ReadAllText(x).Contains("Simulation → attente")),"Rapport Edge");
        }
        Check(Category.Guess("PCSX2")=="Émulateur"&&Category.Guess("Pixel Studio")=="Logiciel Steam"&&Category.Guess("Exemple")=="Jeu complet","Catégories");
        Console.WriteLine("OK 1.6 - catégories, sixième colonne, détection, validation, auto, persistance, rapports et dédoublonnage.");
    }
    static void Open(Form f){
        f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-23000,-23000);
        f.Show();Application.DoEvents();
    }
    static void Preferences(string dir,string known){
        using(var g=new Games(dir,Console.WriteLine)){
            Check(g.Count==1&&g.Names.Count==2,"Catalogue initial");
            g.Configure(new[]{known,"x64.exe","x86.exe"},true,true);
            using(var form=new GameSettings(g)){
                Open(form);
                var list=form.Controls.OfType<ListView>().Single();
                var search=form.Controls.OfType<TextBox>().Single();
                search.Text="x86";
                Check(list.Items.Count==1,"Recherche par variante");
                list.Items[0].Selected=true;
                var menu=list.ContextMenuStrip;
                menu.Items["Choice2"].PerformClick();
                menu.Items["Choice5"].PerformClick();
                Check(list.Items[0].SubItems[1].Text=="Désactivé"&&list.Items[0].SubItems[2].Text=="Autorisées","Choix indépendants");
                menu.Items["Choice0"].PerformClick();
                Check(list.Items[0].SubItems[1].Text.Contains("défaut")&&list.Items[0].SubItems[2].Text=="Autorisées","Héritage partiel");
                menu.Items["Reset"].PerformClick();
                Check(list.Items[0].SubItems[2].Text.Contains("défaut"),"Rétablissement");
                menu.Items["Choice1"].PerformClick();
                menu.Items["Choice5"].PerformClick();
                ((CheckBox)form.Controls.Find("DefaultTrack",true)[0]).Checked=false;
                ((CheckBox)form.Controls.Find("DefaultMute",true)[0]).Checked=false;
                Check(list.Items[0].SubItems[1].Text=="Activé","Exception prioritaire");
                search.Text=known;
                list.Items[0].Selected=true;
                menu.Items["Choice4"].PerformClick();
                Check(list.Items[0].SubItems[1].Text=="Désactivé (défaut)","Suivi par défaut");
                ((Button)form.Controls["Save"]).PerformClick();
                Check(g.Rules.Count==2,"Enregistrement du filtre actif");
            }
        }
        using(var g=new Games(dir,Console.WriteLine)){
            Check(!g.Enabled&&!g.Silent&&g.TrackedCount==1&&g.Tracks("X64.EXE")&&g.Tracks("x86.exe")&&!g.Mutes("x64.exe"),"Relecture par titre");
            g.Poll(0);
            Check(g.SuppressNotifications&&!g.Live.Values.Any(v=>v.Name==known),"Silence indépendant du suivi");
            Check(!g.Add(new GameEvent{App=known,Kind=GameEvent.Crash}),"Événement désactivé");
            using(var form=new GameSettings(g)){
                Open(form);
                var list=form.Controls.OfType<ListView>().Single();
                foreach(ListViewItem item in list.Items)if(item.Text.Contains("Essai"))item.Selected=true;
                list.ContextMenuStrip.Items["Reset"].PerformClick();
                ((Button)form.CancelButton).PerformClick();
                Check(g.Tracks("x64.exe"),"Annuler");
            }
            g.Configure(new[]{known,"x86.exe","x64.exe"},true,false);
            g.Poll(5000);
            Check(g.Live.Count>0&&g.SuppressNotifications,"Suivi et silence");
            g.Configure(new[]{known,"x86.exe","x64.exe"},true,true,new System.Collections.Generic.Dictionary<string,GameRule>{{known,new GameRule{Mute=false}}});
            g.Poll(10000);Check(g.Playing&&!g.SuppressNotifications,"Jeu avec notifications autorisées");
        }
        Console.WriteLine("OK - défauts, filtrage, exceptions, silence sans suivi, notifications autorisées, annulation et persistance.");
    }
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var known=Process.GetCurrentProcess().ProcessName+".exe";
        CheckSchedule(Path.Combine(dir,"V161"));
        Check16(Path.Combine(dir,"V16"));
        File.WriteAllLines(Path.Combine(dir,"Catalogue.tsv"),new[]{
            "Plateforme\tJeu\tExécutable\tFichier",
            "Studio\tEssai\tx64.exe\tT:\\Test\\x64.exe",
            "Studio\tEssai\tx86.exe\tT:\\Test\\x86.exe",
            "Studio\tEssai\tx64.exe\tT:\\Test\\dual\\x64.exe"});
        Preferences(dir,known);
        using(var g=new Games(dir,Console.WriteLine)){
            if(g.Label("X64.exe")!=g.Label("x86.exe"))throw new Exception("Regroupement");
            g.Configure(new[]{known,"League of Legends.exe"},true,true,new System.Collections.Generic.Dictionary<string,GameRule>());
            g.Poll(0);
            if(!g.Playing||!g.Silent||g.ReaderError||g.ScanError)throw new Exception("Échec du suivi");
            g.Add(new GameEvent{App=known,Kind=GameEvent.Crash,Source="Windows 1000",Code="0xC0000005",Module="test.dll",At=DateTime.UtcNow,Record=9});
            g.Live[99999999]=new GameState{Name=known,Warned=true};
            g.Poll(5000);
            if(g.Rows.Count!=2||g.DiskError)throw new Exception("Historique");
            g.Configure(new[]{known,"League of Legends.exe"},false,false);
            g.Poll(8000);
            if(g.Playing)throw new Exception("Pause");
        }
        using(var g=new Games(dir,Console.WriteLine)){
            if(g.Enabled||g.Rows.Count!=2||g.Names.Count!=2)throw new Exception("Relecture");
            using(var f=new GameView(g,delegate{},delegate{return false;})){
                f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-23000,-23000);
                f.Show();Application.DoEvents();

                var list=f.Controls[0].Controls.OfType<ListView>().Single();
                if(list.Items.Count!=2)throw new Exception("Tableau");
                var filter=f.Controls[0].Controls.OfType<FlowLayoutPanel>().SelectMany(p=>p.Controls.OfType<ComboBox>()).First();
                filter.SelectedItem="League of Legends.exe";
                if(list.Items.Count!=0)throw new Exception("Filtre");
                filter.SelectedIndex=0;
                using(var b=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){
                    f.Controls[0].DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                    b.Save(Path.Combine(dir,"Controle.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                f.Close();
            }
        }
        using(var g=new Games(AppDomain.CurrentDomain.BaseDirectory,Console.WriteLine))
        using(var f=new GameSettings(g)){
            Open(f);
            var list=f.Controls.OfType<ListView>().Single();
            Check(list.Items.Count==g.Count,"Liste complète");
            var search=f.Controls.OfType<TextBox>().Single();
            search.Text="fin";Application.DoEvents();
            if(list.Items.Count>1){
                list.Items[1].Selected=true;
                list.ContextMenuStrip.Items["Choice5"].PerformClick();
                list.Items[0].Selected=true;
                list.ContextMenuStrip.Items["Choice2"].PerformClick();
            }
            using(var b=new Bitmap(f.Width,f.Height)){
                f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                b.Save(Path.Combine(dir,"Reglages.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            f.Close();
        }
        Console.WriteLine("OK - détection passive, pause, historique, filtrage. "+dir);return 0;
    }
}
}
