using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
namespace VeilleExplorateur {
class Verification {
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    static VolumeId LocalTestVolume(string dir){
        var volume=VolumeId.Snapshot().Single(v=>v.Letter==dir.Substring(0,2).ToUpperInvariant());
        File.WriteAllText(Path.Combine(dir,"Volumes.txt"),volume.Rule(false));
        return volume;
    }
    static void CheckVolumes(string dir){
        Directory.CreateDirectory(dir);
        var local=LocalTestVolume(dir);
        var blocked=new VolumeId{Letter="X:",Volume=Guid.NewGuid().ToString(),Partition=new string('A',64),Disk=new string('B',64)};
        var rules=new[]{local.Rule(false),blocked.Rule(true)};
        string config=Path.Combine(dir,"Volumes.txt");
        File.WriteAllLines(config,rules);
        var map=new System.Collections.Generic.List<VolumeId>{local,blocked};
        var changed=new VolumeId{Letter="Y:",Volume=blocked.Volume,Partition=blocked.Partition,Disk=blocked.Disk};
        map.Remove(blocked);map.Add(changed);
        Check(!Volumes.Parse(rules.Concat(new[]{changed.Rule(false)}),map).Permits(@"Y:\game"),"Lettre réaffectée");
        changed.Volume=Guid.NewGuid().ToString();changed.Partition=new string('C',64);
        Check(!Volumes.Parse(rules.Concat(new[]{changed.Rule(false)}),map).Permits(@"Y:\game"),"Même disque, autre partition");
        var oldLetter=new VolumeId{Letter="X:",Volume=Guid.NewGuid().ToString(),Partition=new string('D',64),Disk=new string('F',64)};
        map.Add(oldLetter);
        Check(!Volumes.Parse(rules.Concat(new[]{oldLetter.Rule(false)}),map).Permits(@"X:\game"),"Lettre de secours conservée");
        Check(!Volumes.Parse(rules.Concat(new[]{"?"}),map).Active,"Configuration invalide");
        var filter=Volumes.Parse(rules,map);
        foreach(string path in new[]{@"X:\games",@"x:/test",@"Z:\inconnu",@"\\?\X:\jeu",@"\\serveur\jeu",dir+@"\..\jeu",dir+@"\test:autre"}){
            Check(!filter.Permits(path)&&filter.Read(path)==null&&!filter.Children(path,true).Any(),"Refus avant accès");
        }
        Check(filter.Opened==0&&filter.Refused==14,"Aucune ouverture exclue");
        var library=new Library(dir,new string[0],filter);
        int before=filter.Opened;
        library.Steam(@"X:\Steam");
        library.Consider("Test","Test",@"X:\Game");
        library.Root("Test",@"X:\Games");
        Check(filter.Opened==before,"Référence exclue de lanceur");
        string indirect=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"TestIndirect");
        if(Directory.Exists(indirect)){
            string nested=Path.Combine(indirect,"Lien","Donnees");
            Check(filter.Read(Path.Combine(nested,"test.txt"))==null&&!filter.Children(nested,false).Any(),"Jonction intermédiaire");
            Check(!filter.Children(Path.Combine(indirect,"Lien"),true).Any(),"Jonction terminale");
            Check(filter.Read(Path.Combine(indirect,"Cible","Donnees","test.txt"))=="temoin","Témoin direct");
            Console.WriteLine("OK - jonctions ignorées et témoin direct lisible.");
        }
        string folder=Path.Combine(dir,"Bibliotheque"),title=Path.Combine(folder,"Planete");
        Directory.CreateDirectory(title);
        File.WriteAllText(Path.Combine(title,"Planete.exe"),"données fictives");
        File.WriteAllLines(Path.Combine(dir,"Catalogue.tsv"),new[]{"Entête","Test\tAncien\tAncien.exe\tX:\\Games\\Ancien.exe"});
        File.WriteAllLines(Path.Combine(dir,"Bibliotheques.tsv"),new[]{"Test\tX:\\Games","Test\tZ:\\Absent","Test\t"+folder});
        foreach(bool manual in new[]{false,true}){
            using(var g=new Games(dir,Console.WriteLine)){
                g.IncludeLaunchers=false;
                Check(g.Tracks("Ancien.exe")&&g.LocationStatus("Ancien.exe").Contains("Non actualisé"),"Suivi du catalogue exclu");
                if(manual)g.StartSearch(true);else g.Discover(30000);
                Check(g.Scanning!=null&&g.Scanning.Wait(10000),"Fin du test");
                var scan=g.Scanning.Result;
                Check(scan.Filter.Refused>=2&&scan.Errors==0,"Filtre automatique et manuel • "+scan.Filter.Audit+" erreurs "+scan.Errors);
                g.Discover(31000);
                Check(g.Count==2&&g.Tracks("Planete.exe"),"Découverte autorisée et maintien du catalogue");
            }
        }
        File.WriteAllText(config,"configuration invalide");
        using(var g=new Games(dir,Console.WriteLine)){
            g.IncludeLaunchers=false;g.StartSearch(true);g.Scanning.Wait();
            Check(!g.Scanning.Result.Filter.Active&&g.Scanning.Result.Filter.Opened==0&&g.Count==2,"Repli fermé");
        }
        Console.WriteLine("OK 1.6.3 - exclusion avant accès, changement de lettre, autre partition, identité incertaine, manuel, automatique, catalogue, relance.");
    }
    static void CheckSchedule(string dir){
        Directory.CreateDirectory(dir);
        LocalTestVolume(dir);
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
                var button=(Button)form.Controls["GameBar"];
                Check(button.Visible&&button.Text==GameBarControl.Caption&&button.Right<=form.ClientSize.Width&&
                    !form.Controls.OfType<Button>().Any(b=>b!=button&&b.Bounds.IntersectsWith(button.Bounds)),"Bouton Game Bar");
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
        LocalTestVolume(dir);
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
            g.ShellDelay(new Watch{Web=BrowserWindow.Classify(Browser.Identify(Win.Edge),"#32770",null,false)},"Simulation → attente [test.dll]");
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
    static void Check165(string dir,bool testWindows){
        Directory.CreateDirectory(dir);
        bool held=false;
        for(int mask=0;mask<16;mask++){
            bool win=(mask&1)!=0,ctrl=(mask&2)!=0,alt=(mask&4)!=0,shift=(mask&8)!=0;
            bool expected=mask==1;
            Check(WinGFilter.FilterG(ref held,false,win,ctrl,alt,shift)==expected,"Modificateurs de G "+mask);
            Check(WinGFilter.FilterG(ref held,false,win,ctrl,alt,shift)==expected,"Répétition "+mask);
            Check(WinGFilter.FilterG(ref held,true,false,false,false,false)==expected&&!held,"Relâchement "+mask);
        }
        Check(WinGFilter.FilterG(ref held,false,true,false,false,false)&&
            WinGFilter.FilterG(ref held,false,false,false,false,false)&&
            WinGFilter.FilterG(ref held,true,false,false,false,false)&&!held,"Win relâché avant G");
        Check(GameBarControl.Shortcut(true).Contains("peut rouvrir")&&GameBarControl.Shortcut(false).Contains("disponible"),"Message Game Bar");
        long start=DateTime.UtcNow.ToFileTimeUtc(),end=start+4*TimeSpan.TicksPerSecond;
        int calls=0;
        Func<bool> fakeStop=delegate{calls++;return true;};
        var passive=new GameBarControl.LaunchCheck(start,false);
        passive.Consider(start+10,1,start+5,true,fakeStop);
        Check(calls==0&&passive.Status.Contains("malgré"),"Le filtre seul ne ferme rien");
        var active=new GameBarControl.LaunchCheck(start,true);
        active.Consider(start+10,1,start-1,true,fakeStop);
        active.Consider(start+10,2,start,true,fakeStop);
        active.Consider(start+10,3,start+5,false,fakeStop);
        active.Consider(start+10,4,start+11,true,fakeStop);
        active.Consider(end,5,end-1,true,fakeStop);
        Check(calls==0&&active.Status.Contains("déjà présents"),"Antérieur, simultané, non vérifié, futur, délai écoulé");
        active.Consider(start+10,1,start+5,true,fakeStop);
        active.Consider(start+11,1,start+5,true,fakeStop);
        active.Consider(start+11,2,start+5,true,fakeStop);
        active.Consider(end-1,3,end-2,true,fakeStop);
        Check(calls==3&&active.Status.Contains("confirmés"),"Trois nouvelles instances, chacune une seule fois");
        active.Consider(start+12,4,start+6,true,()=>false);
        Check(active.Status.Contains("non confirmé"),"Échec d’arrêt visible");
        string file=Path.Combine(dir,"Preferences.txt");
        File.WriteAllLines(file,new[]{"validation","markdown","recherche=Windows,30,0"});
        using(var g=new Games(dir,Console.WriteLine)){
            Check(!g.BlockWinG&&!g.Filtering,"Désactivé après migration");
            g.Preferences(()=>false,form=>{
                Open(form);
                var box=(CheckBox)form.Controls["BloquerWinG"];
                var after=(CheckBox)form.Controls["FermerApresWinG"];
                var status=(Label)form.Controls["EtatWinG"];
                Check(box.Text.Contains("Windows peut parfois quand même ouvrir la Game Bar"),"Limite du filtre visible");
                Check(status.Text.Contains("\n")&&status.Text.Contains("« Arrêter la Game Bar »")&&
                    TextRenderer.MeasureText(status.Text,status.Font,new Size(status.Width,Int32.MaxValue),TextFormatFlags.WordBreak).Height<=status.Height,
                    "Message Win + G complet sur deux lignes");
                Check(after.Visible&&!after.Checked&&after.Top>box.Bottom&&after.Bottom<form.Controls["EtatWinG"].Top&&
                    form.Controls["EtatWinG"].Bottom<form.Controls["GameBar"].Top,"Case indépendante et état");
                Check(box.Visible&&!box.Checked&&box.Bottom<form.Controls["GameBar"].Top&&
                    box.Top>form.Controls.OfType<CheckedListBox>().Single().Bottom,"Case Win + G");
                using(var b=new Bitmap(form.Width,form.Height)){
                    form.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                    b.Save(Path.Combine(dir,"Parametres.png"),System.Drawing.Imaging.ImageFormat.Png);
                }
                if(testWindows){
                    box.Checked=true;
                    Check(g.BlockWinG&&g.Filtering,"Filtre activé");
                    box.Checked=false;
                    Check(!g.BlockWinG&&!g.Filtering&&!File.ReadAllLines(file).Contains("bloquer-win-g"),"Décochage immédiat");
                    box.Checked=true;
                }
                form.Close();
            });
        }
        if(!testWindows)File.AppendAllText(file,"bloquer-win-g"+Environment.NewLine);
        var again=new Games(dir,Console.WriteLine);
        using(again){
            Check(again.BlockWinG&&!again.CloseAfterWinG&&!again.Listening&&!again.Auto&&again.Reports&&again.Plan.Mode==SearchMode.Windows,"Aucun arrêt automatique après migration");
            again.Options(true,false);
            Check(File.ReadAllLines(file).Contains("bloquer-win-g"),"Choix préservé");
            if(testWindows){
                again.StartWinG();again.StartWinG();
                Check(again.Filtering,"Activation au démarrage");
            }
        }
        Check(!again.Filtering,"Arrêt à la fermeture");
        File.WriteAllLines(file,new[]{"auto","fermer-apres-win-g"});
        using(var opt=new Games(dir,Console.WriteLine)){
            Check(!opt.BlockWinG&&opt.CloseAfterWinG&&!opt.Listening,"Fermeture distincte sans activation de diagnostic");
            opt.Options(false,true);
            Check(File.ReadAllLines(file).Contains("fermer-apres-win-g")&&!File.ReadAllLines(file).Contains("bloquer-win-g"),"Fermeture mémorisée séparément");
        }
        Console.WriteLine("OK 1.6.7 - Win + G, interface, préférences et arrêts simulés. Pose et retrait du filtre Windows = "+testWindows);
    }
    static void Check164(string dir){
        const string xbox="Microsoft.XboxGamingOverlay_8wekyb3d8bbwe",assist="Microsoft.Edge.GameAssist_8wekyb3d8bbwe";
        foreach(var app in new[]{"GameBar.exe","GameBarFTServer.exe","EdgeGameAssist.exe"}){
            var family=app=="EdgeGameAssist.exe"?assist:xbox;
            string path=Path.Combine(dir,app);
            Check(GameBarControl.Matches(app,Win.Session,family,dir,path),"Composant reconnu");
            Check(!GameBarControl.Matches(app,Win.Session+1,family,dir,path)&&
                !GameBarControl.Matches(app,Win.Session,"autre",dir,path)&&
                !GameBarControl.Matches(app,Win.Session,family,dir,Path.Combine(dir,"autre",app)),"Autre session, paquet ou image");
        }
        Check(!GameBarControl.Matches("msedge.exe",Win.Session,assist,dir,Path.Combine(dir,"msedge.exe")),"Protection Edge");
        GameBarControl.VerifyOnly(Console.WriteLine);
        Directory.CreateDirectory(dir);LocalTestVolume(dir);
        var now=DateTime.UtcNow;
        string header="game.frametime_average,player.id,stats.duration,\n";
        string csv=header+"0.008696,secret-test,10,\n0.027027,secret-test,10,\n";
        bool measured;
        var drop=LeagueFrames.Parse(csv,now,now.AddSeconds(25),now.AddSeconds(12),out measured);
        Check(measured&&drop!=null&&drop.Before==115&&drop.After==37,"Cadences estimées");
        Check(LeagueFrames.Parse(csv,now,now.AddSeconds(15),null,out measured)==null&&!measured,"Intervalle futur");
        Check(LeagueFrames.Parse(csv,now,now.AddSeconds(201),null,out measured)==null&&!measured,"Mesure périmée");
        Check(LeagueFrames.Parse(csv,now,now.AddSeconds(90),now.AddSeconds(80),out measured)==null&&measured,"Lancement éloigné");
        Check(LeagueFrames.Parse(csv.Replace("0.027027","0.009"),now,now.AddSeconds(21),null,out measured)==null&&measured,"Variation mineure");
        foreach(string bad in new[]{"","jeu",csv.Replace("10,","NaN,"),csv.Replace("0.027027","0"),csv.Replace("0.027027","NaN"),header+"0.01,privé,10,\n0.08,"})
            Check(LeagueFrames.Parse(bad,now,now.AddMinutes(1),null,out measured)==null,"Données absentes ou incomplètes");
        var names=new Dictionary<int,string>{{11,"Discord.exe"},{12,"NVIDIA Overlay.exe"},{13,"non-suivi.exe"}};
        var visible=new HashSet<int>();
        var timeline=new OverlayHistory();
        Check(!timeline.Observe(now,names,visible,id=>now.AddHours(-2)),"Processus de fond");
        visible.Add(12);
        Check(timeline.Observe(now.AddSeconds(5),names,visible,id=>now),"Apparition de fenêtre");
        Check(!timeline.Observe(now.AddSeconds(10),names,visible,id=>now),"Fenêtre stable");
        names.Clear();visible.Clear();
        timeline.Observe(now.AddSeconds(15),names,visible,id=>now);
        string info=String.Join("\n",timeline.Describe(now.AddSeconds(18),drop));
        Check(info.Contains("apparition proche")&&info.Contains("Discord")&&!info.Contains("non-suivi"),"Composant fermé avant incident");
        Check(!String.Join("",timeline.Describe(now,null)).Contains("apparue"),"Pas d'apparition future");
        Check(!String.Join("",timeline.Describe(now.AddSeconds(200),null)).Contains("NVIDIA"),"Expiration");
        foreach(var name in new[]{"GameBar.exe","EdgeGameAssist.exe","GameOverlayUI.exe","MSI_Companion_SDK.exe","DiscordHookHelper64.exe","NVIDIA Share.exe"})
            Check(OverlayHistory.Known(name),"Composant manquant "+name);
        string stamp=now.ToLocalTime().ToString("yyyy-MM-dd'T'HH-mm-ss");
        string folder=Path.Combine(dir,@"Logs\GameLogs",stamp);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,stamp+"_netstats.csv"),csv);
        string exe=Path.Combine(dir,"Game",LeagueFrames.Exe);
        File.WriteAllLines(Path.Combine(dir,"Catalogue.tsv"),new[]{"Entête","Test\tSimulation\t"+LeagueFrames.Exe+"\t"+exe});
        using(var g=new Games(dir,Console.WriteLine))
        using(var menu=new ToolStripMenuItem()){
            int before=g.Filter.Opened;
            Check(LeagueFrames.Read(g.Filter,@"X:\Jeu\Game\League of Legends.exe",now,null,out measured)==null&&g.Filter.Opened==before,"Volume exclu");
            var playing=new Dictionary<int,string>{{42,LeagueFrames.Exe}};
            var component=new Dictionary<int,string>{{5432101,"GameBar.exe"}};
            g.ObservePlay(now,playing,names,visible);
            visible.Add(5432101);
            g.ObservePlay(now.AddSeconds(10),playing,component,visible);
            g.ObservePlay(now.AddSeconds(25),playing,component,visible);
            Check(g.ObservePlay(now.AddSeconds(35),playing,component,visible),"Baisse automatique");
            var row=g.Rows.Single();
            string report=File.ReadAllText(row.ReportPath);
            Check(row.Kind==GameEvent.Stutter&&report.Contains("115 → 37 FPS")&&report.Contains("Xbox Game Bar")&&
                report.Contains("apparition proche")&&!report.Contains("secret-test")&&!report.Contains(dir),"Rapport local, rapprochement et confidentialité");
            g.ObservePlay(now.AddSeconds(40),playing,names,new HashSet<int>());
            g.ObservePlay(now.AddSeconds(45),playing,component,visible);
            g.ObservePlay(now.AddSeconds(55),playing,component,visible);
            Check(!g.ObservePlay(now.AddSeconds(70),playing,component,visible)&&g.Rows.Count==1,"Anti-doublon");
            g.FillStutters(menu,false);g.FillStutters(menu,false);
            Check(menu.Enabled&&menu.DropDownItems.Count==1,"Commande par jeu");
            g.Options(true,false);g.ObservePlay(now.AddSeconds(75),playing,component,visible);
            g.FillStutters(menu,false);menu.DropDownItems[0].PerformClick();
            Check(g.Rows.Count==2&&g.Rows[0].Source=="Signalement"&&Directory.GetFiles(g.ReportDir,"*.md").Length==1,"Signalement sans rapport");
            g.Reset();g.FillStutters(menu,false);
            Check(!menu.Enabled&&!String.Join("",g.Overlays.Describe(now.AddSeconds(80),null)).Contains("Game Bar"),"Pause et oubli");
        }
        using(var g=new Games(dir,Console.WriteLine)){
            Check(g.Rows.Count==2&&g.Rows.All(x=>x.Kind==GameEvent.Stutter),"Persistance des signalements");
        }
        Console.WriteLine("OK 1.6.4 - superpositions, saccades, cadence LoL, confidentialité, exclusions, pause, historique.");
    }
    static void CheckBrowsers(string dir){
        Directory.CreateDirectory(dir);LocalTestVolume(dir);
        string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string chrome=Path.Combine(pf,@"Google\Chrome\Application\chrome.exe");
        string firefox=Path.Combine(pf,@"Mozilla Firefox\firefox.exe");
        string gx=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\Opera GX\132.0.1.0\opera.exe");
        var paths=new[]{Win.Edge,chrome,firefox,gx,Path.Combine(pf,@"Opera\opera.exe"),
            Path.Combine(pf,@"BraveSoftware\Brave-Browser\Application\brave.exe"),
            Path.Combine(pf,@"Vivaldi\Application\vivaldi.exe"),Path.Combine(pf,@"AVAST Software\Browser\Application\AvastBrowser.exe")};
        Check(paths.Select(path=>Browser.Identify(path).Name).Distinct().Count()==8,"Huit navigateurs, dont Opera GX");
        var opera=new GameEvent{App="opera.exe",BrowserName="Opera",Kind=GameEvent.Crash,Source="Windows 1001",Record=1,At=DateTime.UtcNow};
        Check(!opera.Same(new GameEvent{App=opera.App,BrowserName="Opera GX",Kind=opera.Kind,Source="Windows 1000",Record=2,At=opera.At}),"Deux éditions d’Opera distinctes");
        Check(Browser.Identify(chrome.ToUpperInvariant())==Browser.Identify(chrome)&&
            Browser.Identify(Path.Combine(dir,"chrome.exe"))==null&&Browser.Identify(gx.Replace("132.0.1.0","inconnu"))==null,
            "Casse et refus des chemins étrangers");
        Func<string,long,BrowserOwner> owner=(path,born)=>BrowserOwner.Resolve((IntPtr)101,17,5,born,Win.Session,path,Browser.Chromium);
        var edgeOwner=owner(Win.Edge,12);
        var chromeOwner=BrowserOwner.Resolve((IntPtr)102,18,6,14,Win.Session,chrome,Browser.Chromium);
        Check(edgeOwner!=null&&chromeOwner!=null&&owner(firefox,10)==null&&
            BrowserOwner.Resolve((IntPtr)99,18,6,1,Win.Session+1,chrome,Browser.Chromium)==null&&
            BrowserOwner.Resolve(IntPtr.Zero,18,6,1,Win.Session,chrome,Browser.Chromium)==null,"Session, classe et propriétaire absent");
        var edge=BrowserWindow.Classify(Browser.Identify(Win.Edge),"#32770",edgeOwner,true);
        var other=BrowserWindow.Classify(Browser.Identify(chrome),"#32770",chromeOwner,true);
        var orphan=BrowserWindow.Classify(Browser.Identify(Win.Edge),"#32770",null,true);
        var conflict=BrowserWindow.Classify(Browser.Identify(Win.Edge),"#32770",chromeOwner,true);
        var main=BrowserWindow.Classify(Browser.Identify(Win.Edge),Browser.Chromium,null,false);
        var ff=BrowserWindow.Classify(Browser.Identify(firefox),Browser.Mozilla,null,false);
        Check(ff.App.Exe=="firefox.exe"&&!ff.Dialog&&BrowserWindow.Classify(null,Browser.Chromium,null,false)==null&&
            BrowserWindow.Classify(null,"#32770",chromeOwner,true).App==other.App,"Classe partagée insuffisante, hébergement système");
        Check(BrowserWindow.SaveCaption("Enregistrer sous")&&BrowserWindow.SaveCaption("Save As...")&&
            !BrowserWindow.SaveCaption("Ouvrir")&&!BrowserWindow.SaveCaption("Enregistrer sous · fichier-secret.png"),"Légendes exactes");
        Check(edge.EdgeCandidate(20,15,edgeOwner)&&!edge.EdgeCandidate(17,12,edgeOwner)&&
            !edge.EdgeCandidate(20,15,null)&&!edge.EdgeCandidate(20,15,owner(Win.Edge,13))&&
            !edge.EdgeCandidate(20,15,chromeOwner)&&!other.EdgeCandidate(21,16,chromeOwner)&&
            !main.EdgeCandidate(20,15,edgeOwner)&&!orphan.EdgeCandidate(20,15,edgeOwner)&&
            !conflict.EdgeCandidate(20,15,edgeOwner)&&conflict.Role.Contains("non confirmé"),
            "Seul un auxiliaire Edge distinct avec propriétaire stable peut poursuivre les vérifications");
        var a=new Watch{Web=edge,H=(IntPtr)7,Id=20,Tid=7,Born=15};
        var b=new Watch{Web=other,H=(IntPtr)8,Id=21,Tid=8,Born=16};
        var replacement=new Watch{Web=BrowserWindow.Classify(edge.App,"#32770",owner(Win.Edge,13),true),H=a.H,Id=a.Id,Tid=a.Tid,Born=a.Born};
        Check(a.Key!=replacement.Key,"Réutilisation du PID propriétaire");
        using(var menu=new ToolStripMenuItem()){
            BrowserWindow.FillMenu(menu,new[]{a,b,new Watch{Web=main},new Watch{Web=ff},new Watch{ShellRole="Dossier"}});
            Check(menu.Enabled&&menu.DropDownItems.Count==4&&menu.DropDownItems.Cast<ToolStripItem>().Any(item=>item.Text.Contains("Enregistrer sous • Google Chrome")),"Menu simultané");
            BrowserWindow.FillMenu(menu,new Watch[0],"suivi suspendu");
            Check(!menu.Enabled&&menu.DropDownItems.Count==0,"Aucune ligne périmée");
        }
        using(var g=new Games(dir,Console.WriteLine)){
            g.ShellDelay(a,"Simulation A");g.ShellDelay(b,"Simulation B");g.Poll(100);
            var files=Directory.GetFiles(g.ReportDir,"*.md").Select(File.ReadAllText).ToArray();
            Check(files.Length==2&&files.Any(x=>x.Contains("Enregistrer sous • Microsoft Edge")&&x.Contains("msedge.exe")&&x.Contains("Simulation A"))&&
                files.Any(x=>x.Contains("Enregistrer sous • Google Chrome")&&x.Contains("chrome.exe")&&x.Contains("Simulation B"))&&
                files.All(x=>!x.Contains("explorer.exe")&&!x.Contains(pf)&&!x.Contains(dir))&&g.Rows.Count==0,"Rapports distincts sans chemin ni mélange avec les jeux");
            string data="<Event><Data Name='AppName'>firefox.exe</Data><Data Name='AppPath'>"+System.Security.SecurityElement.Escape(firefox)+"</Data></Event>";
            var e=GameEvent.Parse(1002,"Application Hang",data,DateTime.UtcNow,99);
            Check(e.BrowserName=="Mozilla Firefox"&&!g.Add(e)&&File.ReadAllText(e.ReportPath).Contains("Mozilla Firefox"),"Blocage Windows navigateur");
            Check(GameEvent.Parse(1002,"Application Hang",data.Replace("Mozilla Firefox","Autre"),DateTime.UtcNow,100)==null,"Exécutable homonyme");
            g.Options(true,false);g.ShellDelay(b,"Ignoré");g.Poll(200);
            Check(Directory.GetFiles(g.ReportDir,"*.md").Length==3&&g.Rows.Count==0,"Rapports désactivés et historique de jeu intact");
        }
        Console.WriteLine("OK 1.7.0 - navigateurs, dialogues simultanés, propriétaire incertain ou réutilisé, protection Edge, menu et rapports.");
    }
    static void CheckView(string dir){
        Directory.CreateDirectory(dir);
        var app=Browser.Identify(Win.Edge);
        var main=BrowserWindow.Classify(app,Browser.Chromium,null,false);
        var windows=new List<Watch>{new Watch{Web=main},new Watch{Web=main},
            new Watch{Web=BrowserWindow.Classify(app,"#32770",null,true)},
            new Watch{ShellRole="Dossier",IsFolder=true},new Watch{ShellRole="Dossier"}};
        bool paused=false,fail=false;
        int scans=0,reviews=0;
        using(var g=new Games(dir,Console.WriteLine)){
            Func<MainView> create=()=>new MainView(g,()=>paused,delegate{},()=>paused=!paused,
                ()=>reviews++,delegate{},delegate{},delegate{scans++;if(fail)throw new InvalidOperationException();return windows;});
            using(var f=create()){
                f.Sync("Surveillance active",false,false);Open(f);
                var tabs=f.Controls.OfType<TabControl>().Single();
                Action<string> capture=name=>{
                    Application.DoEvents();
                    using(var bitmap=new Bitmap(tabs.Width,tabs.Height)){
                        tabs.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                        bitmap.Save(Path.Combine(dir,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                };
                f.OpenPage(MainView.Page.Home);
                Check(tabs.TabPages.Count==6&&tabs.SelectedIndex==0,"Accueil");
                var cards=tabs.SelectedTab.Controls[0].Controls.OfType<TableLayoutPanel>().ToArray();
                var commands=cards.SelectMany(c=>c.Controls.OfType<Button>()).ToArray();
                Check(cards[1].Controls.OfType<Label>().Any(l=>l.Text.Contains("1 sur 2"))&&!commands[1].Enabled,"Dossiers et examen");
                capture("Accueil");
                f.Sync("Blocage détecté",true,false);commands[1].PerformClick();
                Check(reviews==1,"Examen sur demande");
                commands[0].PerformClick();int before=scans;
                f.Sync("En pause",false,false);
                commands[2].PerformClick();
                var list=tabs.SelectedTab.Controls[0].Controls.OfType<ListView>().Single();
                Check(paused&&list.Items.Count==0&&before==scans,"Pause sans lecture ni résultat périmé");
                paused=false;f.Sync("Surveillance active",false,false);
                Check(list.Items.Count==1&&String.Join("|",list.Items[0].SubItems.Cast<ListViewItem.ListViewSubItem>().Select(s=>s.Text))==
                    "Microsoft Edge|2|1|0|1","Fenêtres et dialogues distincts");
                capture("Navigateurs");
                fail=true;f.Sync("Surveillance active",false,false);fail=false;
                Check(list.Items.Count==0,"Résultats retirés si lecture impossible");
                f.OpenPage(MainView.Page.Games);
                var game=tabs.SelectedTab.Controls.OfType<GameView>().Single();
                var links=game.Controls[0].Controls.OfType<FlowLayoutPanel>().SelectMany(p=>p.Controls.OfType<Button>());
                capture("Jeux");
                links.Single(b=>b.Text=="Paramètres du logiciel").PerformClick();
                var settings=tabs.SelectedTab.Controls.OfType<Form>().Single();
                Check(tabs.SelectedIndex==3&&settings.Controls["BloquerWinG"].Visible&&!game.Visible,"Préférences intégrées");
                Check(settings.Controls.OfType<Label>().Any(l=>l.Visible&&l.Text.Contains("Aucun nouveau titre"))&&
                    !settings.Controls.OfType<Label>().Any(l=>l.Text.Contains("prévue sous peu")),"Aucun titre à valider, volumes à vérifier");
                Check(settings.Controls["Lecteurs"].Enabled,"Gérer les lecteurs");
                capture("Parametres");
                f.OpenPage(MainView.Page.Advice);
                Check(tabs.SelectedTab.Controls[0] is AdviceView,"Accès aux conseils");
                capture("Conseils");
                var tips=(AdviceView)tabs.SelectedTab.Controls[0];
                var search=(TextBox)tips.Controls.Find("Recherche",true).Single();
                var export=(Button)tips.Controls.Find("Exporter",true).Single();
                Check(!export.Enabled,"Un avertissement de configuration ne doit pas être exporté");
                search.Text="introuvable";
                f.OpenPage(MainView.Page.Software);
                var apps=tabs.SelectedTab.Controls.OfType<SoftwareView>().Single();
                var enable=(CheckBox)apps.Controls.Find("SuiviLogiciels",true).Single();
                var input=(ComboBox)apps.Controls.Find("NomLogiciel",true).Single();
                var buttons=apps.Controls[0].Controls.OfType<FlowLayoutPanel>().SelectMany(p=>p.Controls.OfType<Button>()).ToList();
                Check(!enable.Checked&&!enable.Enabled,"Aucun suivi par défaut");
                input.Text="Retouche.exe";buttons.Single(b=>b.Text=="Ajouter").PerformClick();
                Check(enable.Enabled&&!enable.Checked&&!g.TracksSoftware("Retouche.exe"),"Ajout seul sans surveillance");
                enable.Checked=true;
                Check(g.TracksSoftware("Retouche.exe"),"Activation logicielle");
                g.Add(new GameEvent{Software=true,App="Retouche.exe",At=DateTime.UtcNow,Kind=GameEvent.Crash,Source="Windows 1000",Module="exemple.dll"});
                f.Sync("Surveillance active",false,false);
                var incidents=(ListView)apps.Controls.Find("Incidents des logiciels",true).Single();
                Check(incidents.Items.Count==1,"Incident dans la bonne vue");
                capture("Logiciels");
                buttons.Single(b=>b.Text=="Conseils et diagnostics").PerformClick();
                var currentTip=tabs.SelectedTab.Controls[0].Controls[0].Controls.OfType<ComboBox>().Single();
                Check(((Advice)currentTip.SelectedItem).Incident==g.SoftwareRows[0],"Conseil de l’incident sélectionné");
                Check(search.Text==""&&export.Enabled,"Ouverture directe malgré une recherche incompatible");
                var start=(DateTimePicker)tips.Controls.Find("Du",true).Single();
                var end=(DateTimePicker)tips.Controls.Find("Au",true).Single();
                var reset=(Button)tips.Controls.Find("Reinitialiser",true).Single();
                var day=DateTime.Today.AddDays(-3);
                g.Rows.Add(new GameEvent{App="Démo.exe",At=day.ToUniversalTime(),Kind=GameEvent.Crash,Source="Windows 1000"});
                g.Rows.Add(new GameEvent{App="Démo.exe",At=day.AddDays(1).AddSeconds(-1).ToUniversalTime(),Kind=GameEvent.Crash,Source="Windows 1000"});
                g.Rows.Add(new GameEvent{App="Démo.exe",At=day.AddDays(1).ToUniversalTime(),Kind=GameEvent.Slow,Source="Fenêtre"});
                g.AdviceRevision++;tips.UpdateList();
                Check(((Advice)currentTip.SelectedItem).Incident==g.SoftwareRows[0],"Sélection conservée après mise à jour");
                search.Text="EXEMPLE.DLL";
                Check(currentTip.Items.Count==1&&((Advice)currentTip.SelectedItem).Incident.Software,"Recherche par module");
                search.Text="demo";
                Check(currentTip.Items.Count==3,"Accents et casse");
                var useStart=(CheckBox)tips.Controls.Find("ActiverDu",true).Single();
                var useEnd=(CheckBox)tips.Controls.Find("ActiverAu",true).Single();
                useStart.Checked=true;start.Value=day;useEnd.Checked=true;end.Value=day;
                Check(currentTip.Items.Count==2&&export.Enabled,"Dates locales inclusives");
                capture("Recherche");
                var filtered=currentTip.Items.Cast<Advice>().Select(a=>a.Incident);
                using(var popup=new ExportPreview(filtered)){
                    Open(popup);
                    var text=(TextBox)popup.Controls.Find("TexteExport",true).Single();
                    Check(text.ReadOnly&&text.Text.Contains("Jeu · Plantage · Windows 1000 — 2")&&!text.Text.Contains("Logiciel"),"Aperçu filtré");
                    using(var bmp=new Bitmap(popup.Width,popup.Height)){
                        popup.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                        bmp.Save(Path.Combine(dir,"Export.png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                    var output=Path.Combine(dir,"Export.md");
                    Check(!File.Exists(output),"Aucun fichier avant confirmation");
                    start.Value=day.AddDays(1);
                    Check(!export.Enabled&&currentTip.Text.Contains("incorrecte"),"Période inversée");
                    popup.SaveNew(output);
                    Check(File.ReadAllText(output)==text.Text,"Aperçu figé identique au fichier");
                    bool refused=false;
                    try{popup.SaveNew(output);}catch(IOException){refused=true;}
                    Check(refused,"Pas de remplacement de fichier");
                    popup.Close();
                }
                useStart.Checked=false;
                Check(currentTip.Items.Count==2&&export.Enabled,"Date de fin seule");
                useEnd.Checked=false;
                Check(currentTip.Items.Count==3,"Désactivation des dates");
                useStart.Checked=true;
                Check(currentTip.Items.Count==1&&((Advice)currentTip.SelectedItem).Incident.Kind==GameEvent.Slow,"Date de début seule");
                reset.PerformClick();
                Check(!start.Enabled&&!end.Enabled&&search.Text==""&&currentTip.Items.Cast<Advice>().Count(a=>a.Incident!=null)==4,"Réinitialisation");
                search.Text="Aucun résultat";
                Check(!export.Enabled&&((Advice)currentTip.SelectedItem).Incident==null,"Aucun résultat, aucune donnée périmée");
                var secret=new GameEvent{App="Privé.exe",Software=true,At=day,Kind=GameEvent.Hang,Source="Privé",Module="Privé.dll",
                    ReportPath=@"C:\Privé",Note="Privé",Code="0xBAADF00D",BrowserName="Privé",NearbyOverlay="Privé",Record=456789};
                var summary=DiagnosticExport.Summary(new[]{secret});
                Check(summary.Contains("Logiciel · Blocage")&&!new[]{"Privé","BAADF00D","456789",day.Year.ToString()}.Any(summary.Contains),
                    "Aucune donnée libre ni date dans l’export");
                secret.Kind="Privé";
                Check(DiagnosticExport.Summary(new[]{secret})=="","Type inconnu refusé");
                Check(DiagnosticExport.Category(new GameEvent{App="msedge.exe"})=="Navigateur"&&
                    DiagnosticExport.Category(new GameEvent{App="explorer.exe"})=="Explorateur","Catégories de session");
                var normal=f.Size;f.Size=f.MinimumSize;Application.DoEvents();
                Check(tips.HorizontalScroll.Visible&&tips.VerticalScroll.Visible,"Défilement des diagnostics sur petit écran");
                f.Size=normal;Application.DoEvents();
                Console.WriteLine("OK 2.1.0 - recherche, dates, export filtré, confidentialité et aperçu.");
                f.OpenPage(MainView.Page.Software);
                buttons.Single(b=>b.Text=="Retirer de la liste").PerformClick();
                Check(!enable.Checked&&!g.SoftwareEnabled&&g.SoftwareNames.Count==0&&incidents.Items.Count==1,"Retrait sans effacer l’historique");
                f.OpenPage(MainView.Page.Settings);
                before=scans;f.Sync("Surveillance active",false,false);
                Check(scans==before,"Pas de lecture des fenêtres dans les paramètres");
                f.Size=f.MinimumSize;Application.DoEvents();
                Check(tabs.SelectedTab.VerticalScroll.Visible,"Défilement des réglages sur petit écran");
                settings.Controls.OfType<Button>().Single(b=>b.Text=="Accueil").PerformClick();
                Check(tabs.SelectedIndex==0,"Retour à l’accueil");
                f.OpenPage(MainView.Page.Games);
                Check(game==tabs.SelectedTab.Controls[0]&&game.Visible,"Réutilisation du même onglet");
                f.Close();
                Check(f.IsDisposed&&game.IsDisposed&&settings.IsDisposed,"Fermeture de la fenêtre et de ses vues");
            }
            using(var other=create()){
                other.ShowInTaskbar=false;other.StartPosition=FormStartPosition.Manual;other.Location=new Point(-23000,-23000);
                other.OpenPage(MainView.Page.Settings);
                Check(other.Controls.OfType<TabControl>().Single().SelectedIndex==3,"Réouverture directe");
                other.Close();
            }
        }
        Console.WriteLine("OK 1.8.0 - onglets, compteurs, pause, alerte, accès directs, défilement, fermeture et réouverture.");
    }
    static void CheckSoftware(string dir,string known){
        Directory.CreateDirectory(dir);
        string name="Retouche.exe";
        var snapshot=new Dictionary<int,string>{{82,name}};
        var hung=new Dictionary<IntPtr,Games.SoftwareWindow>{{(IntPtr)1,new Games.SoftwareWindow(82,true)}};
        var ok=new Dictionary<IntPtr,Games.SoftwareWindow>{{(IntPtr)1,new Games.SoftwareWindow(82,false)}};
        var gone=new Dictionary<IntPtr,Games.SoftwareWindow>();
        var appFile=Path.Combine(dir,"Logiciels.txt");
        var incidents=Path.Combine(dir,"Incidents-logiciels.tsv");
        using(var g=new Games(dir,Console.WriteLine)){
            Check(!g.SoftwareEnabled&&!File.Exists(appFile)&&!File.Exists(incidents),"Logiciels facultatifs");
            g.Configure(new[]{"Jeu.exe"},true,true);
            foreach(string invalid in new[]{@"C:\prive\Doc.exe","notes.txt","explorer.exe","msedge.exe","Jeu.exe","VeilleExplorateur.exe","GameBar.exe"}){
                bool refused=false;
                try{g.ConfigureSoftware(new[]{invalid},true);}catch(ArgumentException){refused=true;}
                Check(refused&&!File.Exists(appFile),"Nom refusé "+invalid);
            }
            g.ConfigureSoftware(new[]{name,"retouche.EXE"},true);
            Check(g.SoftwareNames.Count==1&&g.TracksSoftware("RETOUCHE.exe")&&!g.Tracks(name)&&!g.Mutes(name),"Séparation des jeux");
            g.ObserveSoftware(0,snapshot,hung);g.ObserveSoftware(29999,snapshot,hung);
            Check(g.SoftwareRows.Count==0,"Seuil de 30 secondes");
            g.ObserveSoftware(30000,snapshot,hung);g.ObserveSoftware(35000,snapshot,hung);
            Check(g.SoftwareRows.Count==1&&g.SoftwareRows[0].Kind==GameEvent.Slow,"Gel sans doublon");
            g.ObserveSoftware(40000,snapshot,ok);
            Check(g.SoftwareRows.Count==2&&g.SoftwareRows[0].Kind==GameEvent.Back,"Reprise confirmée");
            g.ObserveSoftware(45000,snapshot,hung);g.ObserveSoftware(75000,snapshot,hung);
            g.ObserveSoftware(80000,snapshot,gone);
            Check(g.SoftwareRows.Count==3,"Disparition sans fausse reprise");
            g.ObserveSoftware(85000,snapshot,hung);g.Reset();g.ObserveSoftware(120000,snapshot,hung);
            Check(g.SoftwareRows.Count==3,"Pause sans faux gel");
            g.ObserveSoftware(150000,snapshot,hung);g.ObserveSoftware(155000,new Dictionary<int,string>(),gone);
            Check(g.SoftwareRows.Count==5&&g.SoftwareRows[0].Kind==GameEvent.Left,"Fin après blocage");
            var stamp=DateTime.UtcNow;
            var crash=GameEvent.Parse(1000,"Application Error",@"<Event><Data Name='AppName'>C:\Privé\Retouche.exe</Data><Data Name='ModuleName'>C:\Privé\essai.dll</Data></Event>",stamp,52);
            crash.Software=true;g.Add(crash);g.Add(crash);
            g.Add(new GameEvent{App=name,Software=true,Kind=GameEvent.Crash,At=stamp,Source="Windows 1001",Record=53});
            g.SaveSoftwareHistory();
            Check(g.SoftwareRows.Count==6&&!g.Playing&&g.Rows.Count==0&&!File.ReadAllText(incidents).Contains("Privé"),"Historique local séparé et doublons");
            var reports=Directory.GetFiles(g.ReportDir,"*.md").Select(File.ReadAllText).ToArray();
            Check(reports.Length==4&&reports.All(r=>r.Contains("Catégorie — Logiciel")&&!r.Contains("superpositions")&&!r.Contains("Privé")),"Rapports logiciels");
            Check(g.Suggestions().Any(a=>a.Incident==crash&&a.Try.Contains("logiciel")),"Conseil logiciel");
        }
        using(var g=new Games(dir,Console.WriteLine)){
            Check(g.TracksSoftware(name)&&g.SoftwareRows.Count==6&&g.SoftwareRows.All(x=>x.Software),"Relecture");
            g.ConfigureSoftware(new[]{name},false);
            g.Add(new GameEvent{Software=true,App=name,At=DateTime.UtcNow,Kind=GameEvent.Hang,Source="Windows 1002"});
            Check(!g.TracksSoftware(name)&&g.SoftwareRows.Count==6,"Arrêt immédiat");
            g.Configure(new string[0],false,false);
            g.Options(false,false);
            g.ConfigureSoftware(new[]{known},true);
            g.Poll(100);
            Check(!g.Playing&&!g.ReaderError&&g.RunningSoftware.Contains(known),"Logiciel actif sans jeu ni rapports");
            g.Configure(new[]{known},true,true);
            Check(!g.TracksSoftware(known)&&g.Tracks(known),"Priorité au catalogue de jeux");
            g.ConfigureSoftware(new string[0],false);
        }
        Console.WriteLine("OK 2.0.0 - logiciels, désactivation par défaut, pause, reprise, historique, séparation des jeux, rapports et conseils.");
    }
    static void CheckAdvice(string dir){
        Directory.CreateDirectory(dir);
        var plan=DrivePlan.Read(dir);
        var local=plan.Ids.Single(id=>id.Letter==plan.Home);
        var choices=plan.Choices.ToArray();
        Check(choices.Count(c=>c==DrivePlan.Allow)==1,"Nouvelle installation, seul le lecteur de Vigie proposé");
        using(var dialog=new DriveDialog(plan)){
            Open(dialog);
            Check(dialog.Controls[0].Controls.OfType<DataGridView>().Single().Rows.Count==choices.Length,"Liste de lecteurs");
            dialog.Close();
        }
        var config=Path.Combine(dir,"Volumes.txt");
        Check(!File.Exists(config),"Annulation sans écriture");
        var first=plan.Save(choices);
        Check(first.Active&&first.Permits(dir),"Création locale");
        bool stale=false;try{plan.Save(choices);}catch(IOException){stale=true;}
        Check(stale,"Refus de remplacer des règles modifiées");
        string initial=File.ReadAllText(config);
        var second=DrivePlan.Read(dir);second.Save(second.Choices);
        Check(File.ReadAllText(Directory.GetFiles(dir,"*.bak").Single())==initial,"Sauvegarde des règles");
        var other=new VolumeId{Letter="X:",Volume=Guid.NewGuid().ToString(),Partition=new string('A',64),Disk=new string('B',64),Model="Exemple"};
        var sibling=new VolumeId{Letter="Y:",Volume=Guid.NewGuid().ToString(),Partition=new string('D',64),Disk=other.Disk,Model="Exemple"};
        var sampleLocal=new VolumeId{Letter=local.Letter,Volume=local.Volume,Disk=local.Disk,Partition=local.Partition,Model="Disque système"};
        var ids=new List<VolumeId>{sampleLocal,other,sibling};
        var fixture=new DrivePlan(dir,ids,initial+other.Rule(true)+"\n# exemple");
        var deny=fixture.Build(fixture.Choices);
        Check(deny.Contains("# exemple")&&deny.Contains(other.Rule(true))&&!Volumes.Parse(deny,ids).Permits(@"X:\Jeux"),"Exclusion conservée");
        var offline=new DrivePlan(dir,new List<VolumeId>{local},String.Join("\n",deny));
        Check(offline.Build(offline.Choices).Contains(other.Rule(true)),"Support absent conservé");
        bool conflict=false;
        try{fixture.Build(new[]{DrivePlan.Allow,DrivePlan.Deny,DrivePlan.Allow});}catch(InvalidOperationException){conflict=true;}
        Check(conflict,"Exclusion du disque prioritaire");
        var grant=Volumes.Parse(fixture.Build(new[]{DrivePlan.Allow,DrivePlan.Allow,DrivePlan.Ignore}),ids);
        Check(grant.Permits(@"X:\Jeux")&&!grant.Permits(@"Y:\Jeux"),"Autorisation explicite par partition");
        using(var dialog=new DriveDialog(fixture)){
            Open(dialog);
            using(var bmp=new Bitmap(dialog.Width,dialog.Height)){
                dialog.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(Path.Combine(dir,"Lecteurs.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            dialog.Close();
        }
        using(var g=new Games(dir,Console.WriteLine)){
            Check(!g.Suggestions().Any(),"Aucune fausse alerte");
            var now=DateTime.UtcNow;
            var sample=new GameEvent{App="Essai.exe",Kind=GameEvent.Stutter,At=now,Source="Signalement"};
            g.Rows.Add(sample);
            Check(g.Suggestions().Single().Confidence.Contains("Faible"),"Signalement seul");
            var obs=new OverlayHistory();
            obs.Observe(now,new Dictionary<int,string>{{1,"Discord.exe"}},new HashSet<int>(),i=>now);
            Check(obs.Nearby(now,null)==null,"Un client seul ne motive pas le conseil");
            obs.Observe(now.AddSeconds(1),new Dictionary<int,string>{{2,"GameBar.exe"}},new HashSet<int>{2},i=>now);
            sample.NearbyOverlay=obs.Nearby(now.AddSeconds(2),null);
            Check(g.Suggestions().Single().Try.Contains("Xbox Game Bar")&&obs.Nearby(now.AddMinutes(2),null)==null,"Indice proche uniquement");
            for(int i=1;i<3;i++)g.Rows.Add(new GameEvent{App="Essai.exe",Kind=GameEvent.Crash,At=now.AddDays(-i),Module="test.dll",Source="Windows 1000"});
            g.Add(new GameEvent{App="msedge.exe",At=now,Kind=GameEvent.Hang,Source="Windows 1002"});
            var tips=g.Suggestions().ToList();
            Check(tips.Count==4&&tips.Count(t=>t.Evidence.Contains("Même module"))==1&&tips.Any(t=>t.Try.Contains("Enregistrer sous"))&&
                  tips.All(t=>!String.IsNullOrEmpty(t.Undo)),"Récurrence, navigateur et retour en arrière");
        }
        Console.WriteLine("OK 1.9.0 - conseils locaux, indices, autorisations, sauvegarde, conflit et annulation.");
    }
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var known=Process.GetCurrentProcess().ProcessName+".exe";
        CheckView(Path.Combine(dir,"V210"));
        CheckSoftware(Path.Combine(dir,"Logiciels"),known);
        CheckAdvice(Path.Combine(dir,"Conseils"));
        CheckBrowsers(Path.Combine(dir,"V170"));
        CheckVolumes(Path.Combine(dir,"V163"));
        Check164(Path.Combine(dir,"V164"));
        Check165(Path.Combine(dir,"V165"),args.Contains("--test-filtre"));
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
