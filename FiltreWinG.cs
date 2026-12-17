using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VeilleExplorateur {
// Seul le dernier signal Win + G est transmis en mémoire au fil de l'interface.
sealed class WinGFilter : IDisposable {
    const int KeyboardLL=13, G=0x47, LeftWin=0x5B, RightWin=0x5C, Shift=16, Ctrl=17, Alt=18;
    const int Down=0x100, Up=0x101, SysDown=0x104, SysUp=0x105;
    delegate IntPtr Callback(int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
    static extern IntPtr SetWindowsHookEx(int type,Callback callback,IntPtr module,uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr handle);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

    readonly Thread worker;
    readonly ManualResetEventSlim ready=new ManualResetEventSlim();
    volatile bool enabled;
    Control pump;
    Exception failure;
    bool blocked,gDown;
    readonly bool suppress;
    long signal;
    internal long TakeSignal(){return Interlocked.Exchange(ref signal,0);}
    internal bool Active{get{return enabled&&worker.IsAlive;}}

    // Un relâchement de Win avant G ne doit pas transmettre la répétition de G.
    internal static bool FilterG(ref bool held,bool release,bool win,bool ctrl,bool alt,bool shift){
        if(release){bool swallow=held;held=false;return swallow;}
        held=held||(win&&!ctrl&&!alt&&!shift);
        return held;
    }
    static bool Pressed(int key){return GetAsyncKeyState(key)<0;}
    IntPtr Check(int code,IntPtr message,IntPtr data){
        if(enabled&&code==0&&Marshal.ReadInt32(data)==G&&(Marshal.ReadInt32(data,8)&0x10)==0){
            int m=message.ToInt32();
            if(m==Up||m==SysUp){
                gDown=false;
                if(FilterG(ref blocked,true,false,false,false,false)&&suppress)return new IntPtr(1);
            }else if(m==Down||m==SysDown){
                if(!gDown){
                    gDown=true;
                    if(FilterG(ref blocked,false,Pressed(LeftWin)||Pressed(RightWin),Pressed(Ctrl),Pressed(Alt),Pressed(Shift)))
                        Interlocked.Exchange(ref signal,DateTime.UtcNow.ToFileTimeUtc());
                }
                if(blocked&&suppress)return new IntPtr(1);
            }
        }
        return CallNextHookEx(IntPtr.Zero,code,message,data);
    }
    internal WinGFilter(bool suppressG){
        suppress=suppressG;
        worker=new Thread(Run){IsBackground=true,Name="Vigie Win + G"};
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        ready.Wait();
        if(failure!=null){Dispose();throw new InvalidOperationException("Filtre Win + G indisponible.",failure);}
    }
    // Une boucle dédiée évite de retarder le clavier pendant les analyses de Vigie.
    void Run(){
        Callback callback=Check;
        IntPtr hook=IntPtr.Zero;
        try{
            using(pump=new Control()){
                pump.CreateControl();
                hook=SetWindowsHookEx(KeyboardLL,callback,GetModuleHandle(null),0);
                if(hook==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
                enabled=true;
                ready.Set();
                Application.Run();
            }
        }catch(Exception ex){failure=ex;}
        finally{
            enabled=false;
            if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);
            GC.KeepAlive(callback);
            ready.Set();
        }
    }
    public void Dispose(){
        enabled=false;
        if(worker.IsAlive&&pump!=null&&!pump.IsDisposed){
            try{pump.BeginInvoke((Action)Application.ExitThread);}catch(InvalidOperationException){}
        }
        if(worker.Join(1500))ready.Dispose();
    }
}

partial class Games {
    WinGFilter filterWinG;
    System.Windows.Forms.Timer winGTimer;
    GameBarControl.LaunchCheck launch;
    internal string WinGStatus{get;private set;}
    internal bool BlockWinG{get;private set;}
    internal bool CloseAfterWinG{get;private set;}
    internal bool Listening{get{return filterWinG!=null&&filterWinG.Active;}}
    internal bool Filtering{get{return BlockWinG&&Listening;}}
    void CheckLaunch(object sender,EventArgs args){
        if(!Listening)return;
        long press=filterWinG.TakeSignal();
        if(press!=0){
            launch=new GameBarControl.LaunchCheck(press,CloseAfterWinG);
            WinGStatus="Win + G détecté. Vérification des nouveaux composants…";
        }
        if(launch==null)return;
        try{
            if(launch.Poll(log))return;
            WinGStatus=launch.Status;
        }catch(Exception){
            WinGStatus="Vérification interrompue. Vérifie la Game Bar manuellement.";
        }
        launch=null;
    }
    internal void StartWinG(){
        if(!(BlockWinG||CloseAfterWinG)||Listening)return;
        try{SetFilter(BlockWinG,CloseAfterWinG);}
        catch(Exception ex){
            log("Filtre Win + G indisponible • "+ex.GetBaseException().Message);
            MessageBox.Show("La détection de Win + G n’a pas pu démarrer. Vérifie les paramètres de Vigie.","Vigie");
        }
    }
    void SetFilter(bool block,bool close=false){
        if(winGTimer!=null){winGTimer.Dispose();winGTimer=null;}
        launch=null;WinGStatus=null;
        if(filterWinG!=null){filterWinG.Dispose();filterWinG=null;}
        if(!block&&!close)return;
        filterWinG=new WinGFilter(block);
        winGTimer=new System.Windows.Forms.Timer{Interval=250};
        winGTimer.Tick+=CheckLaunch;
        winGTimer.Start();
    }
    void ChangeWinG(bool block,bool close){
        try{
            SetFilter(block,close);
            SaveOptions(Auto,Reports,Plan,block,close);
            BlockWinG=block;CloseAfterWinG=close;
        }catch{
            SetFilter(BlockWinG,CloseAfterWinG);
            throw;
        }
    }
}
}
