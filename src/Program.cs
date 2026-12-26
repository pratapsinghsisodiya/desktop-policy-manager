using System;
using System.Drawing;
using System.Windows.Forms;
using System.Security.Principal;
using Microsoft.Win32;
using System.Threading;
using System.Reflection;
[assembly: AssemblyProduct("Desktop Policy Manager")]
[assembly: AssemblyDescription("Per-user Windows desktop restrictions and recovery")]
[assembly: AssemblyFileVersion("1.0.2.0")]
[assembly: AssemblyTitle("Desktop Policy Manager")]
[assembly: AssemblyVersion("1.0.2.0")]

namespace DesktopPolicies {
sealed class Manager : Form {
    const string BasePath = @"Software\Microsoft\Windows\CurrentVersion\Policies\";
    const string Store = @"SOFTWARE\OpenDesktopPolicyManager\OriginalValues\";
    static readonly string[,] Rules = {
        {"Remove desktop and Explorer right-click menus","NoViewContextMenu"},
        {"Hide desktop icons and shortcuts","NoDesktop"},
        {"Disable Windows-key shortcuts","NoWinKeys"},
        {"Remove taskbar context menus","NoTrayContextMenu"},
        {"Restrict the Run command","NoRun"},
        {"Restrict Control Panel and Settings","NoControlPanel"},
        {"Restrict Explorer Folder Options","NoFolderOptions"},
        {"Prevent theme changes","NoThemesTab"},
        {"Restrict the wallpaper settings interface","NoChangingWallPaper"},
        {"Hide recent documents from Start","NoRecentDocsMenu"},
        {"Remove network drive mapping commands","NoNetConnectDisconnect"}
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
    static string Key(int i) {
        return BasePath + (Rules[i,1]=="NoChangingWallPaper" ? "ActiveDesktop" : "Explorer");
    }
    static RegistryKey Profile(Account a) {
        if (a==null) throw new InvalidOperationException("Select an account.");
        RegistryKey k=Registry.Users.OpenSubKey(a.Sid,false);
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
            return x==0 || x==1 ? x : 2;
        }
    }
    static int Backup(Account a,int i){
        using(RegistryKey b=Registry.LocalMachine.OpenSubKey(Store+a.Sid,false)){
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
            using(RegistryKey store=Registry.LocalMachine.CreateSubKey(Store+a.Sid)){
                if(after==1){
                    store.SetValue(n,before==-1 ? 10 : 11,RegistryValueKind.DWord);
                    store.Flush();
                    if(Backup(a,i)!=before)throw new InvalidOperationException("Backup verification failed.");
                }
                using(RegistryKey writable=Registry.Users.OpenSubKey(a.Sid,true)){
                    if(writable==null || State(writable,i)!=before)
                        throw new InvalidOperationException("Profile or policy changed. Reload users.");
                    using(RegistryKey target=writable.CreateSubKey(Key(i))){
                        if(after==-1)target.DeleteValue(n,false);
                        else target.SetValue(n,after,RegistryValueKind.DWord);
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
    static string Letters(int mask){
        string s="";
        for(int i=0;i<26;i++) if((mask&(1<<i))!=0)s+=(char)('A'+i)+": ";
        return s.Trim();
    }
    void Drives(){
        Account a=users.SelectedItem as Account;
        if(a==null || a.Sid==admin){MessageBox.Show(this,"Select a target user first.");return;}
        try{
            int before=DriveState(a), request=0;
            bool restoring=before>0;
            using(var store=Registry.LocalMachine.CreateSubKey(Store+a.Sid)){
                int saved=-2,expected=-2;
                if(restoring){
                    string[] parts=(store.GetValue("DriveBackup") as string ?? "").Split('|');
                    if(parts.Length==2 && (parts[0]=="0" || parts[0]=="-1") && int.TryParse(parts[1],out expected))
                        saved=parts[0]=="0"?0:-1;
                }else{
                    if(before==-2)throw new InvalidOperationException("Protected custom drive policy.");
                    using(var d=new Form()){
                        d.Text="Hide drives | "+a.Name;d.Font=Font;d.ClientSize=new Size(475,370);
                        d.StartPosition=FormStartPosition.CenterParent;d.FormBorderStyle=FormBorderStyle.FixedDialog;
                        d.MaximizeBox=false;d.MinimizeBox=false;
                        var hint=new Label{Text="Choose letters to hide in This PC. This does not block file access. The rule also applies to future devices using those letters."};
                        hint.SetBounds(15,12,445,64);
                        var list=new CheckedListBox{CheckOnClick=true,MultiColumn=true,ColumnWidth=72,IntegralHeight=false};
                        list.SetBounds(15,80,445,222);
                        for(int i=0;i<26;i++)list.Items.Add(((char)('A'+i))+":");
                        var ok=new Button{Text="Review",DialogResult=DialogResult.OK,Enabled=false};
                        list.ItemCheck+=delegate(object sender,ItemCheckEventArgs e){ok.Enabled=list.CheckedIndices.Count+(e.NewValue==CheckState.Checked?1:-1)>0;};
                        var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel};
                        ok.SetBounds(225,318,110,35);cancel.SetBounds(350,318,110,35);
                        d.Controls.AddRange(new Control[]{hint,list,ok,cancel});d.CancelButton=cancel;
                        if(d.ShowDialog(this)!=DialogResult.OK)return;
                        foreach(int i in list.CheckedIndices)request|=1<<i;
                    }
                }
                int after=Transition.DriveNext(before,saved,expected,request);
                string question=(restoring?"Restore visibility for ":"Hide in This PC: ")+Letters(restoring?before:request)+"?\r\n\r\n"+a+
                    "\r\n\r\nThis only changes visibility. Direct paths can still work.\r\nTo change letters, restore first and then select again.";
                if(MessageBox.Show(this,question,"Confirm drive visibility",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                if(DriveState(a)!=before)throw new InvalidOperationException("Drive policy changed. Review again.");
                Record(a,-1,before,"Requested drive state "+after);
                if(!restoring){
                    string backup=before+"|"+after;
                    store.SetValue("DriveBackup",backup,RegistryValueKind.String);store.Flush();
                    if(!backup.Equals(store.GetValue("DriveBackup")))throw new InvalidOperationException("Backup failed.");
                }
                using(var root=Registry.Users.OpenSubKey(a.Sid,true)){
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
                message.Text=a.Name+(restoring?" - Drive visibility restored.":" - Hidden letters: "+Letters(after)+". Click Hide / restore to restore.");
            }
        }catch(Exception ex){MessageBox.Show(this,ex.Message+"\r\nCheck drive settings before retrying.","Drive visibility");}
    }
    void ShowGuide(){
        MessageBox.Show(this,@"1. Sign in to the target account. Switch to an administrator without signing out.
2. Choose Reload users and check the target name and account ID (SID).
3. Choose one restriction, check the confirmation and select Yes to proceed.
4. Save work. Sign the target user out and back in to check the result.

Hide / restore lets you choose letters in This PC. Click it again to restore the set. Files remain accessible by path.

Enable restriction applies the rule in that row to the selected user only.
Disable & restore turns off that restriction and restores its saved setting.
For example, disabling the right-click restriction brings back the menus if no other policy blocks them. It leaves the mouse and the account active.

Enabled = the restriction is set.
Disabled = the restriction is explicitly off.
Not configured = this user has no value for the rule. Windows uses its defaults or other applicable policies.
Protected = the app cannot safely change this row. A backup may be missing or the value may be custom. Ask the administrator who manages it.","User guide | Desktop Policy Manager",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    Manager(){
        Text="Desktop Policy Manager 1.0.2";
        Font=new Font("Segoe UI",10);BackColor=Color.FromArgb(245,248,251);
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(850,700);
        AutoScroll=true;AutoScaleMode=AutoScaleMode.Dpi;
        Caption("Desktop Policy Manager",20,14,340,true).Font=new Font(Font.FontFamily,16,FontStyle.Bold);
        MakeButton("Hide / restore",365,12,140).Click+=delegate{Drives();};
        MakeButton("&User guide",520,12,144).Click+=delegate{ShowGuide();};
        MakeButton("Reload users",680,12,144).Click+=delegate{LoadUsers();};
        Caption("Target user",20,61,110,true);
        users.DropDownStyle=ComboBoxStyle.DropDownList;users.SetBounds(136,57,688,33);Controls.Add(users);
        Caption("Enable applies a restriction. Disable && restore returns that one setting to its previous state for the selected user.",20,98,812,false).Font=new Font(Font.FontFamily,9);
        Caption("Restriction",20,140,430,true);Caption("Registry status",475,140,180,true);
        Caption("Action",657,140,140,true);
        for(int i=0;i<actions.Length;i++){
            int row=i, y=170+38*i;
            Caption(Rules[i,0],20,y+5,450,false);
            states[i]=Caption("-",475,y+5,178,false);
            actions[i]=MakeButton("-",657,y,167);
            actions[i].Click+=delegate{Change(row);};
        }
        message.SetBounds(20,599,810,44);message.ForeColor=Color.DarkSlateGray;Controls.Add(message);
        Caption("Sign out of the target account and back in to check the effect. Company policies may override these settings.",20,645,810,false).Font=new Font(Font.FontFamily,9);
        users.SelectedIndexChanged+=delegate{UpdateRows();};
        LoadUsers();
    }
    void LoadUsers(){
        users.Items.Clear();
        foreach(string sid in Registry.Users.GetSubKeyNames()){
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
            message.Text="Disable restores the original setting. Pre-existing restrictions without a backup from this edition are protected.";
        }catch(Exception e){ResetRows();message.Text=e.Message;}
    }
    static void Record(Account a,int i,int old,string outcome){
        using(RegistryKey log=Registry.LocalMachine.CreateSubKey(@"SOFTWARE\OpenDesktopPolicyManager\Audit")){
            string actor=WindowsIdentity.GetCurrent().User.Value;
            string id=DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff")+"-"+Guid.NewGuid().ToString("N");
            log.SetValue(id,"1.0.2 | "+actor+" | "+a.Sid+" | "+(i<0?"NoDrives":Rules[i,1])+" | "+old+" | "+outcome);
            log.Flush();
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
        if(MessageBox.Show(this,prompt,"Confirm policy change",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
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
            if(actions[i].Tag!=null)message.Text="Verified for "+a.Name+" | "+Rules[i,0]+" | "+states[i].Text;
        }catch(Exception ex){UpdateRows();MessageBox.Show(this,ex.Message+"\r\nCheck the refreshed status before retrying.","Policy change",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
    [STAThread] static void Main(){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{
            bool first;
            using(Mutex guard=new Mutex(true,@"Global\DesktopPolicyManager_v1",out first)){
                if(!first){MessageBox.Show("Close the other policy manager first.");return;}
                if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)){MessageBox.Show("Administrator access required.");return;}
                Application.Run(new Manager());
            }
        }catch(Exception e){MessageBox.Show(e.Message,"Desktop Policy Manager");}
    }
}
}
