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
    static readonly List<PosterFocusPress> observers=new();
    readonly nint window;
    nint hook;
    volatile bool lost;

    PosterFocusPress(nint window){this.window=window;}

    internal static PosterFocusPress Begin(){
        if(!Application.isFocused)return null;
        var window=PosterWindowMessages.GetForegroundWindow();
        uint thread=PosterWindowMessages.GetWindowThreadProcessId(window,out uint process);
        if(thread!=0&&process!=Environment.ProcessId)return null;
        var press=new PosterFocusPress(window);
        if(thread!=0){
            lock(observers)observers.Add(press);
            press.hook=PosterWindowMessages.SetWindowsHookExW(4,Callback,0,thread); // WH_CALLWNDPROC
            if(press.hook==0)lock(observers)observers.Remove(press);
        }
        return press;
    }

    internal bool Held=>!lost&&Application.isFocused;

    static nint OnMessage(int code,nint wParam,nint data){
        if(code>=0){
            var message=Marshal.PtrToStructure<WindowMessage>(data);
            // Keyboard focus may move between controls inside the same active window.
            bool deactivated=message.message==Activate&&((long)message.wParam&0xffff)==0;
            if(deactivated||message.message==ActivateApp&&message.wParam==0){
                lock(observers){
                    foreach(var press in observers)
                        if(press.window==message.window)press.lost=true;
                }
            }
        }
        return PosterWindowMessages.CallNextHookEx(0,code,wParam,data);
    }

    public void Dispose(){
        nint registration=Interlocked.Exchange(ref hook,0);
        if(registration==0)return;
        lock(observers)observers.Remove(this);
        PosterWindowMessages.UnhookWindowsHookEx(registration);
    }
}
