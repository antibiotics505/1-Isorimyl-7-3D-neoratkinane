using System.Reflection;
using UnityEngine;
namespace UnityEngine {
    public struct Vector2 {}
    public struct Rect {}
    public class ExitGUIException : Exception {}
    public enum EventType { Repaint, Used }
    public class Event {
        public static Event current;
        public EventType type;
        public void Use() => type = EventType.Used;
    }
}
namespace Verse {
    public class ModMetaData { public string PackageIdPlayerFacing; }
    public abstract class Mod {
        public ModMetaData Content = new();
        public abstract string SettingsCategory();
    }
    public static class Language {
        public static string Current = "en";
        public static string Translate(this string key) => Current + "/" + key;
    }
    public class FloatMenuOption(string label, Action callback) {
        public string Label => label;
        public Action action => callback;
    }
    public class Window {
        public Rect windowRect;
        public bool drawShadow, doWindowBackground, doCloseButton, doCloseX, closeOnCancel, absorbInputAroundWindow, preventCameraMotion;
        public virtual Vector2 InitialSize => default;
        public virtual void WindowOnGUI() {}
        public virtual void DoWindowContents(Rect rect) {}
        public virtual void OnCancelKeyPressed() {}
        public virtual void PreClose() {}
        public void Close() => PreClose();
    }
    public class WindowStack {
        readonly HashSet<Window> windows = new();
        public bool IsOpen(Window window) => windows.Contains(window);
        public void Add(Window window) => windows.Add(window);
        public void TryRemove(Window window, bool playSound) => windows.Remove(window);
    }
    public static class Find { public static WindowStack WindowStack = new(); }
    public static class Log {
        public static void Message(string text) {}
        public static void Warning(string text) => Console.Error.WriteLine(text);
    }
}
namespace RimWorld {
    public class Page_ModsConfig : Verse.Window {}
}
namespace RatkinSettingsEntryProof {
    internal class DevelopmentHtmlSession : ISettingsPageSession {
        public bool OwnsV107Input => false;
        public Vector2 Size => default;
        public bool Draw(Rect content) => false;
        public void DiscardUnappliedAndDispose() {}
    }
}
namespace HarmonyLib {
    public static class AccessTools {
        public static MethodInfo Method(Type owner, string name, Type[] parameters) => owner.GetMethod(name, parameters);
    }
    public class HarmonyMethod(Type owner, string name) {
        public MethodInfo Method => owner.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static);
    }
    public class Harmony {
        public static int InstallCount;
        public static MethodInfo Target, Postfix;
        public Harmony(string id) {}
        public void Patch(MethodInfo target, HarmonyMethod postfix) {
            InstallCount++;
            Target = target;
            Postfix = postfix.Method;
        }
    }
}
