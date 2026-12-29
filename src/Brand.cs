using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
namespace DesktopPolicies {
sealed partial class Manager {
    static readonly Color Navy=Color.FromArgb(8,27,52);
    static readonly Color Blue=Color.FromArgb(0,91,156);
    static void Brand(Control parent,int width,string title){
        var strip=new Panel{BackColor=Navy};
        strip.SetBounds(0,0,width,66);
        parent.Controls.Add(strip);
        var name=new Label{Text=title,ForeColor=Color.White,TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Segoe UI",14,FontStyle.Bold)};
        name.SetBounds(156,0,width-294,66);strip.Controls.Add(name);
        AddMark(strip,"Provider.png",16,10,132,46);
        AddMark(strip,"Customer.png",width-112,5,94,56);
    }
    static void AddMark(Control host,string file,int x,int y,int w,int h){
        var bytes=Access.PackagePart(file=="Provider.png"?1:2);
        if(bytes==null)return;
        using(var stream=new MemoryStream(bytes))
        using(var image=Image.FromStream(stream)){
            if(image.Width>1600 || image.Height>1600)throw new InvalidOperationException("Invalid logo dimensions.");
            var mark=new PictureBox{Image=new Bitmap(image),SizeMode=PictureBoxSizeMode.StretchImage};
            mark.SetBounds(x,y,w,h);host.Controls.Add(mark);
            mark.Disposed+=delegate{mark.Image.Dispose();};
        }
    }
    static Form Welcome(Action<string> reset=null){
        var d=new Form{Text="Desktop Policy Manager | Sign in",ClientSize=new Size(756,625),AutoScroll=true,
            StartPosition=FormStartPosition.CenterScreen,MaximizeBox=true,MinimizeBox=false,BackColor=Color.White,Font=new Font("Segoe UI",11),AutoScaleMode=AutoScaleMode.Dpi};
        Brand(d,756,"Desktop Policy Manager");
        Action<string,int,int,int> label=(text,x,y,w)=>{
            var l=new Label{Text=text,ForeColor=Navy,AutoSize=false};l.SetBounds(x,y,w,29);d.Controls.Add(l);
        };
        label("Application sign-in   /   Windows may ask for administrator approval next.",28,84,710);
        label("User ID",30,130,116);label("Password",30,192,116);
        var user=new TextBox{Font=new Font("Segoe UI",18),MaxLength=64};
        var pass=new TextBox{Font=user.Font,MaxLength=128,UseSystemPasswordChar=true};
        user.SetBounds(151,119,373,46);pass.SetBounds(151,181,373,46);d.Controls.AddRange(new Control[]{user,pass});
        TextBox field=user;
        user.Enter+=delegate{field=user.ReadOnly?pass:user;};pass.Enter+=delegate{field=pass;};
        Func<string,int,int,int,Button> button=(text,x,y,w)=>{
            var b=new Button{Text=text,ForeColor=Navy,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(240,245,250),TabStop=false};
            b.FlatAppearance.BorderSize=0;b.SetBounds(x,y,w,52);d.Controls.Add(b);return b;
        };
        var login=button("Sign in",548,114,176);login.BackColor=Blue;login.ForeColor=Color.White;login.TabStop=true;
        var cancel=button("Cancel",548,176,176);cancel.DialogResult=DialogResult.Cancel;
        d.AcceptButton=login;d.CancelButton=cancel;
        var info=new Label{Text="Use the application ID and password. Never enter your Windows password here.",ForeColor=Blue};
        info.SetBounds(30,245,706,40);d.Controls.Add(info);
        string[] rows={"1234567890","qwertyuiop","asdfghjkl","zxcvbnm","@#$!%+-_."};
        for(int r=0;r<rows.Length;r++)for(int i=0;i<rows[r].Length;i++){
            var key=button(rows[r][i].ToString(),29+70*i,292+62*r,64);
            key.Click+=delegate{if(field.ReadOnly)return;field.Focus();if(field.TextLength-field.SelectionLength<field.MaxLength)field.SelectedText=key.Text;};
        }
        var shift=button("ABC",519,478,100);
        shift.Click+=delegate{
            bool upper=shift.Text=="ABC";
            foreach(Control item in d.Controls)if(item is Button && item.Text.Length==1)
                item.Text=upper?item.Text.ToUpperInvariant():item.Text.ToLowerInvariant();
            shift.Text=upper?"abc":"ABC";field.Focus();
        };
        button("Erase",627,478,96).Click+=delegate{
            if(field.ReadOnly)return;field.Focus();if(field.SelectionLength==0 && field.SelectionStart>0)field.Select(field.SelectionStart-1,1);
            field.SelectedText="";
        };
        button("Clear",659,540,64).Click+=delegate{if(field.ReadOnly)return;field.Clear();field.Focus();};
#if SETUP
        bool configure=true;
#else
        bool configure=reset!=null;
#endif
        if(configure){
        d.Text="Desktop Policy Manager | Setup";
        foreach(Control c in d.Controls)if(c.Text.StartsWith("Application sign-in"))c.Text="Create your application login for this PC. Use a separate password.";
        login.Text="Next";
        info.Text="Use at least 12 characters. Keep this password with authorized staff.";
        if(reset!=null){
            d.Text="Desktop Policy Manager | Reset password";
            foreach(Control c in d.Controls)if(c.Text.StartsWith("Create your"))c.Text="IT verified. Choose a new application password for the existing user ID.";
            user.Text=Access.LoginName;user.ReadOnly=true;field=pass;
        }
        string initial=null;
        login.Click+=delegate{
            if(initial==null){
                if(String.IsNullOrWhiteSpace(user.Text)||user.Text.Trim()!=user.Text||user.Text.Contains("|")||
                   String.IsNullOrWhiteSpace(pass.Text)||pass.Text.Length<12||pass.Text.Contains("|")){
                    MessageBox.Show(d,"Enter an ID without outer spaces and a password of at least 12 characters. Avoid |.");return;
                }
                initial=pass.Text;pass.Clear();user.ReadOnly=true;login.Text=reset==null?"Install":"Reset";
                info.Text="Enter the same password again, then confirm.";pass.Focus();return;
            }
            if(pass.Text!=initial){pass.Clear();info.Text="Passwords differ. Re-enter your password or cancel and start again.";pass.Focus();return;}
            login.Enabled=false;
            try{
#if SETUP
                Install(user.Text,pass.Text);
#else
                reset(pass.Text);
#endif
                d.DialogResult=DialogResult.OK;}
            catch(Exception e){MessageBox.Show(d,e.Message,"Desktop Policy Manager");d.DialogResult=DialogResult.Cancel;}
            finally{pass.Clear();initial=null;}
        };
        }
#if !SETUP
        else {
        info.SetBounds(30,235,498,54);
        var forgot=button("Forgot password?",535,234,189);
        forgot.Height=48;
        forgot.TabStop=true;
        forgot.Click+=delegate{
            pass.Clear();d.DialogResult=DialogResult.Cancel;
            StartRecovery();
        };
        int failures=0;
        login.Click+=delegate{
            try{
                login.Enabled=false;
                var cert=Access.Unlock(user.Text,pass.Text);
                pass.Clear();
                if(cert!=null){d.Tag=cert;d.DialogResult=DialogResult.OK;return;}
                info.ForeColor=Color.Maroon;
                info.Text="Incorrect application ID or password. Check capital letters and try again.";
                if(++failures>=3){MessageBox.Show(d,"Sign-in failed. The app will close.");d.DialogResult=DialogResult.Cancel;}
                pass.Focus();
            }catch(Exception){MessageBox.Show(d,"Sign-in unavailable. Contact IT.");d.DialogResult=DialogResult.Cancel;}
            finally{login.Enabled=true;}
        };
        }
#endif
        d.Shown+=delegate{if(reset!=null)pass.Focus();else user.Focus();};
        return d;
    }
}
}