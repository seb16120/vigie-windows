using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace VeilleExplorateur {
// La fenêtre présente la surveillance du Guard. Elle ne pilote pas son cycle de vie.
sealed class MainView : Form {
    internal enum Page { Home, Browsers, Games, Settings, Advice, Software }
    SoftwareView software;
    AdviceView advice;
    static readonly Color Ink=Color.FromArgb(22,42,66),Teal=Color.FromArgb(0,98,107),Paper=Color.FromArgb(244,247,251);
    readonly TabControl tabs=new TabControl{Dock=DockStyle.Fill,Padding=new Point(20,9),AccessibleName="Sections de Vigie"};
    readonly Label status=new Label(),folders=new Label(),browsers=new Label(),titles=new Label(),browserStatus=new Label();
    readonly ListView list=new ListView{View=View.Details,FullRowSelect=true,HeaderStyle=ColumnHeaderStyle.Nonclickable,
        BorderStyle=BorderStyle.FixedSingle,Dock=DockStyle.Fill,AccessibleName="Fenêtres par navigateur"};
    readonly Button pause,review;
    readonly Games games;
    readonly Func<bool> paused;
    readonly Func<List<Watch>> scan;
    readonly Action changed;
    bool unavailable;
    string lastRows;

    static Button Command(string text,Action run,int width=192){
        var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Ink,
            Size=new Size(width,37),Anchor=AnchorStyles.Right,Margin=new Padding(0,0,12,0)};
        b.FlatAppearance.BorderColor=Color.FromArgb(181,198,215);
        b.Click+=delegate{run();};return b;
    }
    static Label Caption(string text,float size,bool bold=false){
        return new Label{Text=text,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),
            Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
    }
    static TableLayoutPanel Stack(params int[] sizes){
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=sizes.Length,Padding=new Padding(22,14,22,12)};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(int px in sizes)layout.RowStyles.Add(new RowStyle(px==0?SizeType.Percent:SizeType.Absolute,px==0?100:px));
        return layout;
    }
    static TableLayoutPanel Card(string title,Label detail,Button action,bool banner=false){
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=2,Padding=new Padding(16,6,6,6),
            Margin=new Padding(0,4,0,6),BackColor=banner?Ink:Color.White,ForeColor=banner?Color.White:Ink};
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent,50));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent,50));
        var heading=Caption(title,banner?11:13,true);
        heading.TextAlign=ContentAlignment.BottomLeft;
        panel.Controls.Add(heading,0,0);
        detail.Dock=DockStyle.Fill;detail.AutoEllipsis=true;detail.UseMnemonic=false;
        detail.ForeColor=banner?Color.White:Teal;
        if(banner)detail.Font=new Font("Segoe UI",17,FontStyle.Bold);
        else detail.Padding=new Padding(0,4,0,0);
        panel.Controls.Add(detail,0,1);panel.Controls.Add(action,1,0);panel.SetRowSpan(action,2);
        return panel;
    }
    internal MainView(Games data,Func<bool> off,Action settingsChanged,Action toggle,Action inspect,
                      Action journal,Action guide,Func<List<Watch>> windows){
        games=data;paused=off;scan=windows;changed=settingsChanged;
        Text="Vigie pour Windows  ·  "+typeof(MainView).Assembly.GetName().Version.ToString(3);
        StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        Font=new Font("Segoe UI",10);ForeColor=Ink;BackColor=Paper;ClientSize=new Size(1024,674);
        MinimumSize=new Size(720,460);
        foreach(string name in new[]{"Accueil","Navigateurs","Jeux et incidents","Paramètres du logiciel","Conseils et diagnostics","Logiciels"})
            tabs.TabPages.Add(new TabPage(name){BackColor=Paper,AutoScroll=true});
        Controls.Add(tabs);
        pause=Command("Suspendre",toggle);
        review=Command("Examiner un blocage…",inspect);
        var home=Stack(116,0,0,0,65,41);
        tabs.TabPages[0].AutoScrollMinSize=new Size(694,530);
        tabs.TabPages[0].Controls.Add(home);
        home.Controls.Add(Card("Vigie pour Windows",status,pause,true),0,0);
        home.Controls.Add(Card("Explorateur de fichiers",folders,review),0,1);
        home.Controls.Add(Card("Navigateurs",browsers,Command("Voir les fenêtres",()=>SelectPage(Page.Browsers))),0,2);
        home.Controls.Add(Card("Jeux et incidents",titles,Command("Voir les incidents",()=>SelectPage(Page.Games))),0,3);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(0,10,0,0)};
        actions.Controls.Add(Command("Conseils et diagnostics",()=>SelectPage(Page.Advice),181));
        actions.Controls.Add(Command("Ouvrir le journal",journal,134));
        actions.Controls.Add(Command("Rapports Markdown",games.OpenReports,153));
        actions.Controls.Add(Command("Mode d’emploi",guide,120));
        home.Controls.Add(actions,0,4);
        home.Controls.Add(Caption("Fermer cette fenêtre laisse Vigie dans la zone de notification. Double-clique sur le dossier jaune pour la rouvrir.",9),0,5);

        var web=Stack(52,42,0,68);
        tabs.TabPages[1].Controls.Add(web);
        web.Controls.Add(Caption("Fenêtres des navigateurs",17,true),0,0);
        browserStatus.Dock=DockStyle.Fill;browserStatus.ForeColor=Teal;
        web.Controls.Add(browserStatus,0,1);
        foreach(string col in new[]{"Navigateur","Fenêtres","Enregistrer sous","Autres dialogues","Propriétaire incertain"})
            list.Columns.Add(col,160);
        list.SizeChanged+=delegate{list.Columns[0].Width=Math.Max(220,list.ClientSize.Width-644-SystemInformation.VerticalScrollBarWidth);};
        web.Controls.Add(list,0,2);
        web.Controls.Add(Caption("Les fenêtres réduites sont comptées. Les onglets ne sont pas détaillés.\nLa dernière colonne indique combien de dialogues ont un propriétaire non confirmé.",10),0,3);
        tabs.SelectedIndexChanged+=delegate{RenderPage();};
        ResizeEnd+=delegate{RefreshSummary();};
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr window,int command);
    internal void OpenPage(Page page){
        if(!Enabled)return;
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        if(!Visible){Show();ShowWindow(Handle,5);}
        SelectPage(page);Activate();
    }
    void SelectPage(Page page){
        if(tabs.SelectedIndex==(int)page)RenderPage();
        else tabs.SelectedIndex=(int)page;
    }
    void RenderPage(){
        var page=tabs.SelectedTab;
        if(page==null)return;
        if(tabs.SelectedIndex==(int)Page.Software){
            if(software==null){
                software=new SoftwareView(games,incident=>{SelectPage(Page.Advice);advice.SelectIncident(incident);});
                page.Controls.Add(software);
            }
        }else if(tabs.SelectedIndex==(int)Page.Advice){
            if(advice==null){
                advice=new AdviceView(games,()=>SelectPage(Page.Settings));
                page.Controls.Add(advice);
            }
        }else if(page.Controls.Count==0){
            Action home=()=>SelectPage(Page.Home);
            bool settings=tabs.SelectedIndex==(int)Page.Settings;
            Form child=settings?games.CreatePreferences(paused,home):
                new GameView(games,changed,paused,()=>SelectPage(Page.Settings),home);
            child.TopLevel=false;child.FormBorderStyle=FormBorderStyle.None;
            child.BackColor=Paper;child.ForeColor=Ink;
            if(settings){
                page.AutoScrollMinSize=child.Size;
                page.Resize+=delegate{child.Left=Math.Max(0,(page.ClientSize.Width-child.Width)/2);};
                child.Left=Math.Max(0,(page.ClientSize.Width-child.Width)/2);
            }else{
                page.AutoScrollMinSize=child.MinimumSize;
                child.Dock=DockStyle.Fill;
            }
            page.Controls.Add(child);child.Show();
        }
        RefreshSummary();
    }
    internal void Sync(string text,bool alert,bool inactive,bool refresh=true){
        unavailable=inactive;
        status.Text=text;
        pause.Text=paused()?"Reprendre":"Suspendre";
        review.Enabled=alert&&!paused()&&!inactive;
        review.Text=review.Enabled?"Examiner un blocage…":"Aucune alerte à examiner";
        if(paused()||inactive)review.Text="Examen indisponible";
        if(refresh)RefreshSummary();
    }
    void RefreshSummary(){
        if(!Visible||WindowState==FormWindowState.Minimized)return;
        if(tabs.SelectedIndex==(int)Page.Advice&&advice!=null)advice.UpdateList();
        if(tabs.SelectedIndex==(int)Page.Software&&software!=null)software.Render(paused()||unavailable);
        if(tabs.SelectedIndex>1)return;
        string reason=paused()?"Surveillance suspendue":unavailable?"Session indisponible":null;
        titles.Text=reason??(games.Status()+"   ·   "+Number(games.TrackedCount,"titre suivi","titres suivis")+
            "   ·   "+Number(games.Rows.Count,"événement","événements"));
        List<Watch> windows=null;
        if(reason==null)try{windows=scan();}catch{reason="État des fenêtres indisponible";}
        if(reason!=null){
            folders.Text=browsers.Text=browserStatus.Text=reason;list.Items.Clear();lastRows=null;return;
        }
        var dirs=windows.Where(w=>w.Role=="Dossier").ToList();
        folders.Text=dirs.Count==0?"Aucune fenêtre de dossier": "Fenêtres isolées du Bureau   ·   "+dirs.Count(w=>w.IsFolder)+" sur "+dirs.Count;
        var web=windows.Where(w=>w.Web!=null).Select(w=>w.Web).ToList();
        var groups=web.GroupBy(w=>w.App.Name).OrderBy(g=>g.Key).ToList();
        browsers.Text=web.Count==0?"Aucune fenêtre reconnue":Number(groups.Count,"navigateur","navigateurs")+
            "   ·   "+Number(web.Count(w=>!w.Dialog),"fenêtre","fenêtres")+"   ·   "+Number(web.Count(w=>w.Dialog),"dialogue","dialogues");
        browserStatus.Text=browsers.Text+"   ·   Actualisé à "+DateTime.Now.ToString("HH:mm:ss");
        var rows=groups.Select(g=>new[]{g.Key,g.Count(w=>!w.Dialog).ToString(),g.Count(w=>w.SaveAs).ToString(),
            g.Count(w=>w.Dialog&&!w.SaveAs).ToString(),g.Count(w=>w.Dialog&&w.Owner==null).ToString()}).ToList();
        string key=String.Join("|",rows.SelectMany(r=>r));
        if(lastRows==key)return;
        list.BeginUpdate();
        try{list.Items.Clear();foreach(var row in rows)list.Items.Add(new ListViewItem(row));lastRows=key;}
        finally{list.EndUpdate();}
    }
    static string Number(int n,string one,string many){return n+" "+(n<2?one:many);}
}
}
