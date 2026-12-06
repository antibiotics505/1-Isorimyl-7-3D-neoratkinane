using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace RatkinSettingsEntryProof;

// The poster may receive no GUI calls at all between leaving and re-entering the game.
// Observe the pressed window's activation messages until this gesture ends.
internal sealed class PosterFocusPress : IDisposable {
    const uint Activate=0x0006, ActivateApp=0x001c;
    [StructLayout(LayoutKind.Sequential)]
    internal struct WindowMessage {
        internal nint lParam, wParam;
        internal uint message;
        internal nint window;
    }

    // user32 can still be returning from the callback on the window thread during
    // teardown on the game thread. Keep its entry point alive independently of every press.
    static readonly PosterWindowMessages.Hook Callback=OnMessage;
    static readonly PosterWindowMessages.SubclassProc WindowCallback=OnWindowMessage;
    static int nextSubclass;
    static readonly List<PosterFocusPress> observers=new();
    readonly nint window;
    nint hook;
    nuint subclass;
    volatile bool lost;

    PosterFocusPress(nint window){this.window=window;}

    internal static PosterFocusPress Begin(){
        if(!Application.isFocused)return null;
        var window=PosterWindowMessages.GetForegroundWindow();
        uint thread=PosterWindowMessages.GetWindowThreadProcessId(window,out uint process);
        if(thread!=0&&process!=Environment.ProcessId)return null;
        // GetActiveWindow only identifies an active window on this UI thread.
        // It can still identify the receiving window during a failed foreground lookup.
        if(window==0)window=PosterWindowMessages.GetActiveWindow();
        if(window==0)return null;
        var press=new PosterFocusPress(window);
        lock(observers)observers.Add(press);
        if(thread!=0)
            press.hook=PosterWindowMessages.SetWindowsHookExW(4,Callback,0,thread); // WH_CALLWNDPROC
        if(press.hook!=0)return press;
        if(window==PosterWindowMessages.GetActiveWindow()){
            nuint id=unchecked((uint)Interlocked.Increment(ref nextSubclass));
            if(PosterWindowMessages.SetWindowSubclass(window,WindowCallback,id,0)){
                press.subclass=id;
                return press;
            }
        }
        // A later focused MouseUp alone cannot prove this press stayed in the window.
        lock(observers)observers.Remove(press);
        return null;
    }

    internal bool Held=>!lost&&Application.isFocused;

    static nint OnMessage(int code,nint wParam,nint data){
        if(code>=0){
            var message=Marshal.PtrToStructure<WindowMessage>(data);
            Observe(message.window,message.message,message.wParam);
        }
        return PosterWindowMessages.CallNextHookEx(0,code,wParam,data);
    }

    static nint OnWindowMessage(nint window,uint message,nint wParam,nint lParam,nuint id,nuint data){
        Observe(window,message,wParam);
        return PosterWindowMessages.DefSubclassProc(window,message,wParam,lParam);
    }

    static void Observe(nint window,uint message,nint wParam){
        // Keyboard focus can move between child controls of the same active window.
        bool inactive=message==Activate&&((long)wParam&0xffff)==0||message==ActivateApp&&wParam==0;
        if(!inactive)return;
        lock(observers){
            foreach(var press in observers)
                if(press.window==window)press.lost=true;
        }
    }

    public void Dispose(){
        lock(observers){if(!observers.Remove(this))return;}
        if(hook!=0)PosterWindowMessages.UnhookWindowsHookEx(hook);
        else PosterWindowMessages.RemoveWindowSubclass(window,WindowCallback,subclass);
    }
}
