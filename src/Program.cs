using System;
using System.Drawing;
using System.Windows.Forms;
using System.Security.Principal;
using Microsoft.Win32;
using System.Threading;
using System.Reflection;
[assembly: AssemblyProduct("Desktop Policy Manager")]
[assembly: AssemblyDescription("Per-user Windows desktop restrictions and recovery")]
[assembly: AssemblyFileVersion("1.7.5.0")]
[assembly: AssemblyTitle("Desktop Policy Manager")]
[assembly: AssemblyVersion("1.7.5.0")]

namespace DesktopPolicies {
sealed partial class Manager : Form {
#if REGISTRY_TEST
    static RegistryKey Profiles,Machine;
#else
    static readonly RegistryKey Profiles=Registry.Users,Machine=Registry.LocalMachine;
#endif
    const string BasePath = @"Software\Microsoft\Windows\CurrentVersion\Policies\";
    const string Store = @"SOFTWARE\OpenDesktopPolicyManager\OriginalValues\";
    static readonly string[,] Rules = {
        {"Remove desktop and Explorer right-click menus","NoViewContextMenu"},
        {"Hide desktop icons and shortcuts","NoDesktop"},
        {"Limit Windows-key shortcuts (try Win+E)","NoWinKeys"},
        {"Remove taskbar context menus","NoTrayContextMenu"},
        {"Restrict the Run command","NoRun"},
        {"Restrict Control Panel and Settings","NoControlPanel"},
        {"Restrict Explorer Folder Options","NoFolderOptions"},
        {"Prevent theme changes","NoThemesTab"},
        {"Restrict the wallpaper settings interface","NoChangingWallPaper"},
        {"Hide recent documents menu (legacy Start)","NoRecentDocsMenu"},
        {"Remove network drive mapping commands","NoNetConnectDisconnect"},
        {"Remove Quick Settings (Wi-Fi and volume)","DisableControlCenter"},
        {"Block Windows edge swipes (all edges)","AllowEdgeSwipe"}
    };
    sealed class Account {
        public string Name, Sid;
        public override string ToString(){return Name+"   ["+Sid+"]";}
    }
    readonly ComboBox users = new ComboBox();
    readonly Label message = new Label();
    readonly Label[] states = new Label[Rules.GetLength(0)];
    readonly Button[] actions = new Button[Rules.GetLength(0)];
    readonly string admin = WindowsIdentity.GetCurrent().User.Value;
    // This policy uses 0 for blocked. Keep the app's normalized restriction state separate from the DWORD.
    static int ConvertState(int i,int value){
        return Rules[i,1]=="AllowEdgeSwipe" && (value==0 || value==1) ? 1-value : value;
    }
    static string Key(int i) {
        if(Rules[i,1]=="AllowEdgeSwipe")return @"Software\Policies\Microsoft\Windows\EdgeUI";
        if(Rules[i,1]=="DisableControlCenter")return @"Software\Policies\Microsoft\Windows\Explorer";
        return BasePath + (Rules[i,1]=="NoChangingWallPaper" ? "ActiveDesktop" : "Explorer");
    }
    static RegistryKey Profile(Account a) {
        if (a==null) throw new InvalidOperationException("Select an account.");
        RegistryKey k=Profiles.OpenSubKey(a.Sid,false);
        if(k==null) throw new InvalidOperationException("Sign in to the target account, then reload users.");
        return k;
    }
    // -1 absent, 0 disabled, 1 enabled, 2 custom.
    static int State(RegistryKey root,int i) {
        using(RegistryKey key=root.OpenSubKey(Key(i),false)){
            if(key==null) return -1;
            string n=Rules[i,1];
            object v=key.GetValue(n,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            if(v==null) {
                foreach(string name in key.GetValueNames())
                    if(String.Equals(name,n,StringComparison.OrdinalIgnoreCase))return 2;
                return -1;
            }
            if(key.GetValueKind(n)!=RegistryValueKind.DWord || !(v is int)) return 2;
            int x=(int)v;
            return x==0 || x==1 ? ConvertState(i,x) : 2;
        }
    }
    static int Backup(Account a,int i){
        using(RegistryKey b=Machine.OpenSubKey(Store+a.Sid,false)){
            if(b==null)return 2;
            string n=Rules[i,1];
            object x=b.GetValue(n);
            if(!(x is int) || b.GetValueKind(n)!=RegistryValueKind.DWord)return 2;
            return (int)x==10 ? -1 : ((int)x==11 ? 0 : 2);
        }
    }
    static void Write(Account a,int i,int before,int original){
        string n=Rules[i,1];
        int after=Transition.Next(before,original);
        using(RegistryKey root=Profile(a)){
            if(State(root,i)!=before || Backup(a,i)!=original)
                throw new InvalidOperationException("The setting changed. Review it again.");
            using(RegistryKey store=Machine.CreateSubKey(Store+a.Sid)){
                if(after==1){
                    store.SetValue(n,before==-1 ? 10 : 11,RegistryValueKind.DWord);
                    store.Flush();
                    if(Backup(a,i)!=before)throw new InvalidOperationException("Backup verification failed.");
                }
                using(RegistryKey writable=Profiles.OpenSubKey(a.Sid,true)){
                    if(writable==null || State(writable,i)!=before)
                        throw new InvalidOperationException("Profile or policy changed. Reload users.");
                    using(RegistryKey target=writable.CreateSubKey(Key(i))){
                        if(after==-1)target.DeleteValue(n,false);
                        else target.SetValue(n,ConvertState(i,after),RegistryValueKind.DWord);
                        target.Flush();
                    }
                }
                if(State(root,i)!=after)throw new InvalidOperationException("Could not verify the new value.");
                if(after!=1)store.DeleteValue(n,false);
            }
        }
    }
    Label Caption(string text,int x,int y,int w,bool bold){
        Label l=new Label();l.Text=text;l.SetBounds(x,y,w,30);
        if(bold)l.Font=new Font(Font,FontStyle.Bold);
        Controls.Add(l);return l;
    }
    Button MakeButton(string text,int x,int y,int w){
        Button b=new Button();b.Text=text;b.SetBounds(x,y,w,32);
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=Color.Silver;
        b.BackColor=Color.White;Controls.Add(b);return b;
    }
    const string ExplorerPath=BasePath+"Explorer";
    static int DriveState(Account a){
        using(var root=Profile(a))
        using(var key=root.OpenSubKey(ExplorerPath)){
            if(key==null || !Array.Exists(key.GetValueNames(), n=>string.Equals(n,"NoDrives",StringComparison.OrdinalIgnoreCase)))return -1;
            object v=key.GetValue("NoDrives",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            return v is int && key.GetValueKind("NoDrives")==RegistryValueKind.DWord &&
                (int)v>=0 && (int)v<=Transition.AllDrives ? (int)v : -2;
        }
    }
    Button driveAction;
    Label driveStatus;
    void UpdateDrive(Account a){
        int current=DriveState(a);
        bool allowed=current==0 || current==-1;
        if(current>0){
            using(var k=Machine.OpenSubKey(Store+a.Sid)){
                string backup=k==null?null:k.GetValue("DriveBackup") as string;
                allowed=backup=="0|"+current || backup=="-1|"+current;
            }
        }
        driveStatus.Text=!allowed?"Protected":current==Transition.AllDrives?"Enabled":current>0?"Partial (previous)":current==0?"Disabled":"Not configured";
        driveAction.Text=current>0?"Disable":"Enable";
        driveAction.Tag=current;
        driveAction.Enabled=allowed;
    }
    bool ConfirmAction(string text,string title){
#if REGISTRY_TEST
        return TestConfirm(text,title);
#else
        return MessageBox.Show(this,text,title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
#endif
    }
    void Drives(){
        Account a=users.SelectedItem as Account;
        if(a==null || a.Sid==admin){MessageBox.Show(this,"Select a target user first.");return;}
        try{
            int before=DriveState(a), request=0;
            bool restoring=before>0;
            using(var store=Machine.CreateSubKey(Store+a.Sid)){
                int saved=-2,expected=-2;
                if(restoring){
                    string[] parts=(store.GetValue("DriveBackup") as string ?? "").Split('|');
                    if(parts.Length==2 && (parts[0]=="0" || parts[0]=="-1") && int.TryParse(parts[1],out expected))
                        saved=parts[0]=="0"?0:-1;
                }else request=Transition.AllDrives;
                if(!object.Equals(driveAction.Tag,before))throw new InvalidOperationException("Drive policy changed. Review again.");
                int after=Transition.DriveNext(before,saved,expected,request);
                string question=(restoring?"Disable the drive restriction and return to the saved setting?":"Enable Hide all drives (A-Z) in This PC?")+
                    "\r\n\r\n"+a+"\r\n\r\nThis changes visibility only. Direct file paths can still work.";
                if(!ConfirmAction(question,"Confirm drive visibility"))return;
                if(DriveState(a)!=before)throw new InvalidOperationException("Drive policy changed. Review again.");
                Record(a,-1,before,"Requested drive state "+after);
                if(!restoring){
                    string backup=before+"|"+after;
                    store.SetValue("DriveBackup",backup,RegistryValueKind.String);store.Flush();
                    if(!backup.Equals(store.GetValue("DriveBackup")))throw new InvalidOperationException("Backup failed.");
                }
                using(var root=Profiles.OpenSubKey(a.Sid,true)){
                    if(root==null || DriveState(a)!=before)throw new InvalidOperationException("Reload users and check the profile.");
                    using(var key=root.CreateSubKey(ExplorerPath)){
                        if(after==-1)key.DeleteValue("NoDrives",false);
                        else key.SetValue("NoDrives",after,RegistryValueKind.DWord);
                        key.Flush();
                    }
                }
                if(DriveState(a)!=after)throw new InvalidOperationException("Could not verify drive policy.");
                if(restoring)store.DeleteValue("DriveBackup",false);
                Record(a,-1,before,"Verified drive state "+after);
                UpdateRows();
                message.Text=a.Name+(restoring?" - Drive restriction disabled.":" - All drive letters hidden in This PC.");
            }
        }catch(Exception ex){UpdateRows();MessageBox.Show(this,ex.Message+"\r\nCheck drive settings before retrying.","Drive visibility");}
    }
    void Report(){
        var a=users.SelectedItem as Account;
        if(a==null){MessageBox.Show(this,"Select a user first.");return;}
        try{
            UpdateRows();
            var report=new System.Text.StringBuilder("Desktop Policy Manager 1.7.5 | Registry snapshot (no user names)\r\n");
            using(var os=Machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                report.AppendLine(os.GetValue("EditionID")+" "+os.GetValue("DisplayVersion")+" build "+os.GetValue("CurrentBuildNumber")+"."+os.GetValue("UBR"));
            report.AppendLine("Compare after a full sign-out and sign-in. Values do not prove enforcement.");
            report.AppendLine("1 = set, 0 = off, -1 = absent, 2 = custom. Machine values may also apply.");
            using(var root=Profile(a)){
                for(int i=0;i<actions.Length;i++)
                    report.AppendLine(Rules[i,1]+"   user="+ConvertState(i,State(root,i))+"   machine="+ConvertState(i,State(Registry.LocalMachine,i))+"   "+actions[i].Text.Replace("&&","&"));
                report.AppendLine("NoDrives mask = "+DriveState(a)+"   Taskbar = "+taskState.Text);
            }
            using(var d=new Form()){
                d.Text="Diagnostics | Select and copy with Ctrl+A, Ctrl+C";
                d.ClientSize=new Size(720,470);d.StartPosition=FormStartPosition.CenterParent;
                d.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=false,Dock=DockStyle.Fill,Font=Font,Text=report.ToString()});
                d.ShowDialog(this);
            }
        }catch(Exception ex){MessageBox.Show(this,ex.Message);}
    }
    void ShowGuide(){
        MessageBox.Show(this,@"1. Sign in to the target account. Switch to an administrator without signing out.
2. Choose Reload users and check the target name and account ID (SID).
3. Choose one restriction, check the confirmation and select Yes to proceed.
4. Edge swipes covers every screen edge for this user. Quick Settings requires a PC restart. For other restrictions sign out and back in to check the result.

Windows taskbar: Disable hides it now and at future sign-ins. Enable restores it. Check live status before leaving.
Select Diagnostics after signing back in to check saved values.

Hide all drives: Enable hides A-Z in This PC. Disable returns to the saved setting. Direct paths can still work.

Enable restriction applies the rule in that row to the selected user only.
Disable & restore turns off that restriction and restores its saved setting.
For example, disabling the right-click restriction brings back the menus if no other policy blocks them. It leaves the mouse and the account active.

Enabled = the restriction is set.
Disabled = the restriction is explicitly off.
Not configured = this user has no value for the rule. Windows uses its defaults or other applicable policies.
Protected = the app cannot safely change this row. A backup may be missing or the value may be custom. Ask the administrator who manages it.","User guide | Desktop Policy Manager",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    Manager(){
        Text="Desktop Policy Manager 1.7.5";
        Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(245,248,251);
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(850,809);
        AutoScroll=true;AutoScaleMode=AutoScaleMode.Dpi;
        Brand(this,850,"Desktop Policy Manager");
        MakeButton("Diagnostics",20,76,142).Click+=delegate{Report();};
        MakeButton("&User guide",175,76,144).Click+=delegate{ShowGuide();};
        MakeButton("Reload users",680,76,144).Click+=delegate{LoadUsers();};
        Caption("Target user",20,123,110,true);
        users.DropDownStyle=ComboBoxStyle.DropDownList;users.SetBounds(136,119,688,33);Controls.Add(users);
        Caption("Enable applies restrictions. For Windows taskbar, Disable hides it and Enable brings it back.",20,157,812,false).Font=new Font(Font.FontFamily,9);
        Caption("Restriction",20,187,430,true);Caption("Registry status",475,187,180,true);
        Caption("Action",657,187,140,true);
        for(int i=0;i<actions.Length;i++){
            int row=i, y=213+34*i;
            Caption(Rules[i,0],20,y+5,450,false);
            states[i]=Caption("-",475,y+5,178,false);
            actions[i]=MakeButton("-",657,y,167);
            actions[i].Click+=delegate{Change(row);};
        }
        Caption("Hide all drives",20,660,450,false);
        driveStatus=Caption("-",475,660,178,false);
        driveAction=MakeButton("-",657,655,167);
        driveAction.Click+=delegate{Drives();};
        Caption("Windows taskbar (Disable to hide)",20,694,450,false);
        taskState=Caption("-",475,694,178,false);
#if !REGISTRY_TEST
        var barRefresh=new System.Windows.Forms.Timer{Interval=1000};
        barRefresh.Tick+=delegate{if(!barChanging && users.SelectedItem is Account)RefreshBar((Account)users.SelectedItem);};
        Shown+=delegate{barRefresh.Start();};
        FormClosed+=delegate{barRefresh.Dispose();};
#endif
        taskButton=MakeButton("-",657,689,167);taskButton.Click+=delegate{ToggleBar();};
        message.SetBounds(20,729,810,44);message.ForeColor=Color.DarkSlateGray;Controls.Add(message);
        Caption("Other policies may require sign-out and sign-in. Organization policies may override these settings.",20,774,810,false).Font=new Font(Font.FontFamily,9);
        users.SelectedIndexChanged+=delegate{UpdateRows();};
#if !REGISTRY_TEST
        LoadUsers();
#endif
    }
    void LoadUsers(){
        users.Items.Clear();
        foreach(string sid in Profiles.GetSubKeyNames()){
            if(!sid.StartsWith("S-1-5-21-") && !sid.StartsWith("S-1-12-1-"))continue;
            if(sid.Contains("_") || sid==admin)continue;
            try{
                SecurityIdentifier id=new SecurityIdentifier(sid);
                string name=id.Translate(typeof(NTAccount)).Value;
                users.Items.Add(new Account{Name=name,Sid=sid});
            }catch(IdentityNotMappedException){}catch(ArgumentException){}
        }
        users.SelectedIndex=-1;UpdateRows();
    }
    void ResetRows(){
        RefreshBar(null);driveStatus.Text="-";driveAction.Enabled=false;driveAction.Text="-";driveAction.Tag=null;
        for(int i=0;i<actions.Length;i++){
            actions[i].Enabled=false;actions[i].Text="-";actions[i].Tag=null;
            states[i].Text="-";actions[i].BackColor=Color.White;actions[i].ForeColor=Color.Black;
        }
    }
    void UpdateRows(){
        ResetRows();
        Account a=users.SelectedItem as Account;
        message.Text="Select a signed-in user. The administrator running this app is excluded.";
        if(a==null)return;
        try{
            using(RegistryKey root=Profile(a)){
                for(int i=0;i<actions.Length;i++){
                    int s=State(root,i), old=Backup(a,i);
                    bool can=Transition.Allowed(s,old);
                    states[i].Text=s==-1?"Not configured":s==0?"Disabled":s==1?"Enabled":"Custom";
                    Button b=actions[i];b.Tag=new int[]{s,old};
                    b.Text=can?(s==1?"Disable && restore":"Enable restriction"):"Protected";b.Enabled=can;
                    if(can){b.BackColor=s==1?Color.FromArgb(141,60,37):Color.FromArgb(22,88,147);b.ForeColor=Color.White;}
                }
            }
            UpdateDrive(a);RefreshBar(a);
            message.Text="Windows taskbar: Disable hides it. Enable restores it. Other rows apply restrictions with Enable.";
        }catch(Exception e){ResetRows();message.Text=e.Message;}
    }
    static void Record(Account a,int i,int old,string outcome){
        using(RegistryKey log=Machine.CreateSubKey(@"SOFTWARE\OpenDesktopPolicyManager\Audit")){
            string actor=WindowsIdentity.GetCurrent().User.Value;
            string id=DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff")+"-"+Guid.NewGuid().ToString("N");
            log.SetValue(id,"1.7.5 | "+actor+" | "+a.Sid+" | "+(i==-2?"WindowsTaskbar":i<0?"NoDrives":Rules[i,1])+" | "+old+" | "+outcome);
            log.Flush();
            WriteAudit(a,i,old,outcome);
        }
    }
    void Change(int i){
        Account a=users.SelectedItem as Account;
        int[] snapshot=actions[i].Tag as int[];
        if(a==null || a.Sid==admin || snapshot==null || !actions[i].Enabled)return;
        bool restore=snapshot[0]==1;
        string prompt=(restore?"Disable this restriction and restore the saved setting?":"Enable this restriction for the selected user?")+"\r\n\r\n"+Rules[i,0]+"\r\n\r\n"+a;
        prompt+="\r\n\r\n"+(restore?"Only this restriction will be removed. Other policies may still apply.":"Only this row will change. The previous setting will be saved.");
        prompt+="\r\n\r\nRegistry value: "+Rules[i,1]+"\r\nAfter change: "+(snapshot[0]!=1?"Enabled":snapshot[1]==0?"Disabled":"Not configured");
        bool quick=Rules[i,1]=="DisableControlCenter";
        bool edge=Rules[i,1]=="AllowEdgeSwipe";
        if(edge)prompt+="\r\n\r\nThis affects Windows system gestures at ALL screen edges for the selected user, including side swipes. No device-wide changes. Save work and sign out and back in. Test on your Windows edition.";
        if(quick)prompt+="\r\n\r\nRestart Windows after this change. Windows 11 22H2+ Pro, Enterprise, Education or IoT Enterprise. Home support is unconfirmed. Network and audio services stay on.";
        if(!ConfirmAction(prompt,"Confirm policy change"))return;
        try{
            Record(a,i,snapshot[0],"Requested "+(restore?"Disable":"Enable"));
            try { Write(a,i,snapshot[0],snapshot[1]); }
            catch(Exception) {
                try { Record(a,i,snapshot[0],"Error - verify current state"); }catch(Exception){}
                throw;
            }
            try { Record(a,i,snapshot[0],"Verified "+(restore?"Disable":"Enable")); }
            catch(Exception){throw new InvalidOperationException("Change verified, but could not save the final audit entry.");}
            UpdateRows();
            if(edge)message.Text="Edge swipe setting saved for "+a.Name+". Sign out and back in, then test both bottom corners and the center.";
            else if(quick)message.Text="Quick Settings registry change verified. Save your work, restart the PC, then test the bottom swipe and Win+A.";
            else if(actions[i].Tag!=null)message.Text="Registry only: "+states[i].Text+" for "+a.Name+". Save work, sign the target user out and back in, then test.";
        }catch(Exception ex){UpdateRows();MessageBox.Show(this,ex.Message+"\r\nCheck the refreshed status before retrying.","Policy change",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    [STAThread] static void Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{
            if(!Installation.Load(Registry.LocalMachine,Application.ExecutablePath,Installation.PathToApp)){
                if(args.Length==0)MessageBox.Show("This copy is not registered for this computer and location. Ask IT to use the original setup package.","Desktop Policy Manager");
                return;
            }
            if(args.Length==2 && args[0]=="--activate-bar"){
                ActivateForSession(args[1]);return;
            }
            if(args.Length==1 && args[0]=="--taskbar"){RunBar();return;}
            if(args.Length==1 && args[0]=="--recover"){Recovery();return;}
            var initialBinding=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\"+Installation.Root,"Credential",null) as byte[];
            if(args.Length==0){
                EnsureHelper();
                using(var welcome=Welcome()){
                    if(welcome.ShowDialog()!=DialogResult.OK)return;
                    using(var cert=welcome.Tag as System.Security.Cryptography.X509Certificates.X509Certificate2){
                        if(cert==null)return;
                        if(!Access.Elevated()){Access.Elevate(cert);return;}
                    }
                }
            }else if(args.Length!=2 || args[0]!="--handoff" || !Access.Accept(args[1]))return;
            if(!Access.Elevated())return;
            bool first;
            using(Mutex guard=new Mutex(true,@"Global\DesktopPolicyManager_v1",out first)){
                if(!first){MessageBox.Show("Close the other policy manager first.");return;}
                var current=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\"+Installation.Root,"Credential",null) as byte[];
                if(initialBinding==null || current==null || !System.Linq.Enumerable.SequenceEqual(initialBinding,current))
                    throw new InvalidOperationException("Sign-in changed. Open the app again.");
                ExportAudit();
                Application.Run(new Manager());
            }
        }catch(System.ComponentModel.Win32Exception ex)when(ex.NativeErrorCode==1223){return;}
        catch(Exception e){MessageBox.Show(e.Message,"Desktop Policy Manager");}
    }
}
}