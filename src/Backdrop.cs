using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
partial class Luna{
 [ComImport,Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface DesktopInterop{
 [PreserveSig]int CreateDesktopWindowTarget(IntPtr hwnd,[MarshalAs(UnmanagedType.Bool)]bool top,out IntPtr target);
 }
 [StructLayout(LayoutKind.Sequential)]struct QueueOptions{public int size,thread,apt;}
 [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(QueueOptions options,out IntPtr controller);
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int val,int size);
 static IntPtr controller;
 static Compositor compositor;
 class Backdrop:IDisposable{
 DesktopWindowTarget target;
 SpriteVisual sprite;
 CompositionRoundedRectangleGeometry geom;
 CompositionGeometricClip clip;
 CompositionBrush brush;
 public Backdrop(IntPtr hwnd){
 if(compositor==null){
 if(Windows.System.DispatcherQueue.GetForCurrentThread()==null)
 Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new QueueOptions{size=12,thread=2,apt=2},out controller));
 compositor=new Compositor();
 }
 int yes=1;Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(hwnd,17,ref yes,4));
 IntPtr p;Marshal.ThrowExceptionForHR(((DesktopInterop)(object)compositor).CreateDesktopWindowTarget(hwnd,true,out p));
 try{target=(DesktopWindowTarget)Marshal.GetObjectForIUnknown(p);}finally{Marshal.Release(p);}
 sprite=compositor.CreateSpriteVisual();
 geom=compositor.CreateRoundedRectangleGeometry();clip=compositor.CreateGeometricClip(geom);
 sprite.Clip=clip;
 brush=compositor.CreateHostBackdropBrush();
 sprite.Brush=brush;target.Root=sprite;
 }
 public void Size(int w,int h,float radius){
 var size=new Vector2(w,h);geom.Size=size;geom.CornerRadius=new Vector2(radius,radius);sprite.Size=size;
 }
 public void Dispose(){target.Root=null;target.Dispose();sprite.Dispose();clip.Dispose();geom.Dispose();brush.Dispose();}
 }
}
