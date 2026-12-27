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
    const string Blank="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";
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
            var row=new[]{now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz",CultureInfo.InvariantCulture),Environment.MachineName,
                user==""?"Unavailable":domain==""?user:domain+"\\"+user,actor.Name,"Zelar",a.Name??a.Sid,
                i==-2?"Hide taskbar":i==-1?"Hide all drives":Rules[i,0],op,status,a.Sid};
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