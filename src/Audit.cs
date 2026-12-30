using System;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Globalization;
using Microsoft.Win32;
namespace DesktopPolicies {
sealed partial class Manager {
    const string History=@"SOFTWARE\OpenDesktopPolicyManager\Audit15";
    const string Blank=WorkbookTemplate.Blank;
    [DllImport("wtsapi32.dll",CharSet=CharSet.Unicode)]
    static extern bool WTSQuerySessionInformation(IntPtr server,int session,int field,out IntPtr data,out int count);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr data);
    static string SessionValue(int field){
        IntPtr data;int n;
        if(!WTSQuerySessionInformation(IntPtr.Zero,-1,field,out data,out n))return "";
        try{return Marshal.PtrToStringUni(data)??"";}finally{WTSFreeMemory(data);}
    }
    static void WriteAudit(Account a,int i,int old,string outcome){
        var now=DateTimeOffset.Now;
        string user=SessionValue(5),domain=SessionValue(7);
        string op=outcome.Contains("Disable")?"Disable":outcome.Contains("Enable")?"Enable":old>0?"Disable":"Enable";
        string status=outcome.StartsWith("Requested")?"Requested":outcome.StartsWith("Verified")?(i==-2?"Startup entry verified":"Registry verified"):"Error - check state";
        using(var actor=WindowsIdentity.GetCurrent())
        using(var log=Machine.CreateSubKey(History)){
            if(i==-3){op="Reset password";status=outcome;}
            var row=new[]{now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz",CultureInfo.InvariantCulture),Environment.MachineName,
                user==""?"Unavailable":domain==""?user:domain+"\\"+user,actor.Name,Access.LoginName,a.Name??a.Sid,
                i==-3?"Application access":i==-2?"Windows taskbar":i==-1?"Hide all drives":Rules[i,0],op,status,a.Sid};
            log.SetValue(now.UtcDateTime.Ticks.ToString("D19")+"-"+Guid.NewGuid().ToString("N"),row,RegistryValueKind.MultiString);
            log.Flush();
        }
        ExportAudit();
    }
    static string AuditFile {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Audit.xlsx");}}
    static void ExportAudit(){
#if !REGISTRY_TEST
        if(!AuditFile.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)+"\\",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Install in a dedicated folder under Program Files. Standard users must have read and execute access only.");
#endif
        string path=AuditFile,temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                var blank=Convert.FromBase64String(Blank);
                stream.Write(blank,0,blank.Length);stream.Position=0;
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Update)){
                    var entry=zip.GetEntry("xl/worksheets/sheet1.xml");
                    XDocument doc;
                    using(var input=entry.Open())doc=XDocument.Load(input);
                    var ns=doc.Root.Name.Namespace;
                    var body=doc.Root.Element(ns+"sheetData");
                    int r=1;
                    using(var log=Machine.CreateSubKey(History)){
                        foreach(var id in log.GetValueNames().OrderBy(x=>x,StringComparer.Ordinal)){
                            var cells=log.GetValue(id) as string[];
                            if(cells==null||cells.Length!=10||r>=1048576)throw new InvalidDataException("Check audit history.");
                            var row=new XElement(ns+"row",new XAttribute("r",++r));
                            for(int c=0;c<10;c++)row.Add(new XElement(ns+"c",new XAttribute("r",((char)('A'+c)).ToString()+r),new XAttribute("t","inlineStr"),new XElement(ns+"is",new XElement(ns+"t",cells[c]))));
                            body.Add(row);
                        }
                    }
                    body.AddAfterSelf(new XElement(ns+"autoFilter",new XAttribute("ref","A1:J"+r)));
                    using(var output=entry.Open()){output.SetLength(0);output.Position=0;doc.Save(output);}
                }
            }
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }catch(IOException ex){throw new IOException("Close Audit.xlsx and reopen the manager to refresh the audit. Verify the policy status. "+ex.Message,ex);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
}