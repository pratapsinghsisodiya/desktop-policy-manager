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
        var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,file);
        if(!File.Exists(path))return;
        if(new FileInfo(path).Length>524288)throw new InvalidOperationException("Logo file too large.");
        using(var image=Image.FromFile(path)){
            if(image.Width>1600 || image.Height>1600)throw new InvalidOperationException("Invalid logo dimensions.");
            var mark=new PictureBox{Image=new Bitmap(image),SizeMode=PictureBoxSizeMode.StretchImage};
            mark.SetBounds(x,y,w,h);host.Controls.Add(mark);
            mark.Disposed+=delegate{mark.Image.Dispose();};
        }
    }
    static Form Welcome(){
        var d=new Form{Text="Desktop Policy Manager | Administrator sign-in",ClientSize=new Size(650,347),
            StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,BackColor=Color.White,Font=new Font("Segoe UI",10),AutoScaleMode=AutoScaleMode.Dpi};
        Brand(d,650,"Desktop Policy Manager");
        var title=new Label{Text="Administrator sign-in",Font=new Font("Segoe UI",18,FontStyle.Bold),ForeColor=Navy};
        title.SetBounds(32,96,580,44);d.Controls.Add(title);
        var body=new Label{Text="Continue to Windows Security. Enter the Windows administrator account and password used to open this app.\r\n\r\nYour password is checked by Windows and is never saved by the app.",ForeColor=Color.FromArgb(51,69,91)};
        body.SetBounds(35,151,580,110);d.Controls.Add(body);
        var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat,ForeColor=Navy};
        cancel.SetBounds(35,276,108,40);d.Controls.Add(cancel);d.CancelButton=cancel;
        var ok=new Button{Text="Continue to Windows Security",DialogResult=DialogResult.OK,FlatStyle=FlatStyle.Flat,BackColor=Blue,ForeColor=Color.White};
        ok.SetBounds(337,276,278,40);d.Controls.Add(ok);d.AcceptButton=ok;
        return d;
    }
}
}