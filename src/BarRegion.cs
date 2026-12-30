using System;
using System.Runtime.InteropServices;
namespace DesktopPolicies {
sealed partial class Manager {
    const string MaskTag="DesktopPolicyManager.OriginalRegionNone.172";
    [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int left,int top,int right,int bottom);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32.dll")]static extern int GetWindowRgn(IntPtr h,IntPtr region);
    [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr GetProp(IntPtr h,string key);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SetProp(IntPtr h,string key,IntPtr value);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr RemoveProp(IntPtr h,string key);
    static int Area(IntPtr h){
        IntPtr tmp=CreateRectRgn(0,0,0,0);
        if(tmp==IntPtr.Zero)return -1;
        try{return GetWindowRgn(h,tmp);}finally{DeleteObject(tmp);}
    }
    // Keep existing custom regions untouched. USER32 owns a region after successful assignment.
    static bool SetDrawingArea(IntPtr h,bool restore){
        bool marked=GetProp(h,MaskTag)==new IntPtr(1);
        int before=Area(h);
        if(before<0)return false;
        if(restore){
            if(!marked)return true;
            if(before==1 && SetWindowRgn(h,IntPtr.Zero,true)==0)return false;
            RemoveProp(h,MaskTag);return true;
        }
        if(before!=0){
            if(before!=1 && marked)RemoveProp(h,MaskTag);
            return marked && before==1;
        }
        IntPtr empty=CreateRectRgn(0,0,0,0);
        if(empty==IntPtr.Zero)return false;
        if(!SetProp(h,MaskTag,new IntPtr(1)) || SetWindowRgn(h,empty,true)==0){
            DeleteObject(empty);RemoveProp(h,MaskTag);return false;
        }
        return Area(h)==1;
    }
}
}