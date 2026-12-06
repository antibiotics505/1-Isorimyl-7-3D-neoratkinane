using SettingsPresentation;
using System.Globalization;

return args.Contains("--editor")?Precision.Editor():Precision.Run();

static class Precision {
    internal static int Editor(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        int failures=0;
        void Check(string name,bool pass){
            Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");
            if(!pass)failures++;
        }
        foreach((float old,string text,float intended,string tag) in new[]{
            (MathF.BitIncrement(.45f),"45",.45f,"neighbor"),
            (float.Epsilon,"0",0f,"subnormal"),
            (1e-30f,"0",0f,"small normal")}){
            var p=new RatkinRenderSettings{JellyEyeIntensity=old};
            var b=new BookHost(BookHost.Intensity(p));
            string prefill=b.Row.EditNumber(old);
            Console.WriteLine($"{tag} loaded {BitConverter.SingleToInt32Bits(old):X8} editor [{prefill}] target [{text}]");
            Check(tag+" keeps its saved bits on an untouched editor close",
                  !b.Enter(prefill)&&b.draft.Get(b.Row.Id)==old&&b.draft.Pending==0);
            Check(tag+" commits an explicitly entered neighboring grid value",
                  b.Enter(text)&&b.draft.Get(b.Row.Id)==intended&&b.draft.Pending==1);
            b.Apply();
            Check(tag+" saves the entered value exactly once",p.JellyEyeIntensity==intended&&b.Writes==1&&b.Saves==1);
        }
        var regular=new BookHost(.45f,.05f);
        Check("regular percentage editor still opens with its short value",regular.Row.EditNumber(.45f)=="45");
        return failures==0?0:1;
    }
    internal static int Run(){
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        int failures=0;
        void Check(string label,bool pass){
            Console.WriteLine($"{(pass?"PASS":"FAIL")} {label}");
            if(!pass)failures++;
        }
        void Clicks(BookHost b,int direction,int n){for(int i=0;i<n;i++)b.Step(direction);}
        static float Value(BookHost b)=>b.draft.Get(b.Row.Id);
        static string Bits(float v)=>BitConverter.SingleToInt32Bits(v).ToString("X8");
        var p=new RatkinRenderSettings{JellyEyeIntensity=1};
        var book=new BookHost(BookHost.Intensity(p));
        Check("native intensity field commits the displayed starting value",book.Enter("45"));
        book.Apply();
        Check("initial Apply writes the intended float only once",p.JellyEyeIntensity==.45f&&book.Writes==1&&book.Saves==1);
        Clicks(book,-1,9);
        Check("nine decreases reach the live zero bound",book.Display=="0%"&&Value(book)==0&&book.draft.Pending==1);
        Clicks(book,1,9);
        Console.WriteLine($"jelly before {Bits(p.JellyEyeIntensity)} returned {Bits(Value(book))}, label {book.Display}");
        Check("nine increases restore the exact saved intensity",book.Display=="45%"&&Value(book)==p.JellyEyeIntensity);
        Check("round trip to the floor clears the pending badge",book.draft.Pending==0);
        book.Apply();
        Check("Apply after the floor round trip makes no second store or save",book.Saves==1&&book.Writes==1&&p.JellyEyeIntensity==.45f);

        foreach((float original,string tag) in new[]{(float.Epsilon,"subnormal"),(1e-30f,"small normal")}){
            p=new(){JellyEyeIntensity=original};
            var tiny=new BookHost(BookHost.Intensity(p));
            Clicks(tiny,1,5);Clicks(tiny,-1,5);
            Console.WriteLine($"{tag} before {Bits(original)} returned {Bits(Value(tiny))}");
            Check(tag+" survives reversing five button steps",Bits(Value(tiny))==Bits(original)&&tiny.draft.Pending==0);
            tiny.Apply();
            Check(tag+" inverse gesture performs no writes",tiny.Writes==0&&tiny.Saves==0&&Bits(p.JellyEyeIntensity)==Bits(original));
        }

        float next=MathF.BitIncrement(.45f);
        p=new(){JellyEyeIntensity=next};
        var typed=new BookHost(BookHost.Intensity(p));
        Check("typing the neighboring valid grid value records a one ULP change",typed.Enter("45.0")&&Value(typed)==.45f&&typed.draft.Pending==1);
        Clicks(typed,-1,9);Clicks(typed,1,9);
        Check("stepping back to a typed draft preserves its pending one ULP",Value(typed)==.45f&&typed.draft.Pending==1);
        typed.Apply();
        Check("the neighboring typed intensity is written exactly once",p.JellyEyeIntensity==.45f&&typed.Writes==1&&typed.Saves==1);

        var fine=new BookHost(.5f,MathF.BitIncrement(.5f)-.5f,0,1,1);
        Check("a fine-step row accepts a typed next representable float",fine.Enter("0.50000006")&&Value(fine)==MathF.BitIncrement(.5f)&&fine.draft.Pending==1);
        fine.Apply();
        Check("native Apply writes the finer typed value",fine.Writes==1&&fine.Saves==1&&fine.Saved==MathF.BitIncrement(.5f));

        var edit=new BookHost(.45f,.05f);
        edit.Step(1);edit.draft.Set(edit.Row.Id,next);edit.Step(1);edit.Step(-1);
        Check("explicit adjacent Set becomes an exact new step origin",Value(edit)==next&&edit.draft.Pending==1);
        edit.draft.Undo();edit.Step(1);edit.Step(-1);
        Check("Undo restores the saved step origin",Value(edit)==.45f&&edit.draft.Pending==0);
        var clipped=new BookHost(.98f,.05f);clipped.Step(1);clipped.Step(-1);
        Check("a genuine upper clamp starts a fresh run from its endpoint",Value(clipped)==.95f&&clipped.draft.Pending==1);
        var offGrid=new BookHost(.02f,.05f);offGrid.Step(-1);offGrid.Step(1);
        Check("a genuine lower clamp starts a fresh run from its endpoint",Value(offGrid)==.05f&&offGrid.draft.Pending==1);
        var justAcross=new BookHost(MathF.BitIncrement(.95f),.05f);
        justAcross.Step(1);justAcross.Step(-1);
        Check("a real overshoot that displays as the bound rebases the next step",Value(justAcross)==.95f&&justAcross.draft.Pending==1);
        var signed=new BookHost(-.45f,.05f,-1,0,1);
        Clicks(signed,1,9);Clicks(signed,-1,9);
        Check("a zero upper bound also restores the negative start exactly",Value(signed)==-.45f&&signed.draft.Pending==0);
        return failures==0?0:1;
    }
}

namespace SettingsPresentation {
    static class FaceLive47 {internal static bool Ready=>true;}
    static class GUI {internal static void FocusControl(string control){}}
    static class Time {internal static float realtimeSinceStartup=>0;}
    partial class RatkinRenderSettings {internal float JellyEyeIntensity;}
    partial class BookHost {
        SettingRow numberRow,Selected;
        string numberInitial,numberInput;
        internal BookHost(SettingRow row){
            var store=row.Store;
            Row=row with {Store=v=>{store(v);Writes++;}};
            draft=new SettingsDraft(new[]{new SettingChapter("Numbers",Row)},()=>Saves++);
        }
        internal bool Enter(string text){
            int before=draft.Revision;
            numberRow=Selected=Row;
            numberInitial=Row.EditNumber(draft.Get(Row.Id));numberInput=text;
            FinishNumber(true);
            return draft.Revision!=before;
        }
    }
}
