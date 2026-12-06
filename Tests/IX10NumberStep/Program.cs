using SettingsPresentation;

int failures=0;
void Check(string name,bool ok){
    Console.WriteLine($"{(ok?"PASS":"FAIL")} {name}");
    if(!ok)failures++;
}
var book=new BookHost(1,.05f);
book.draft.FinishNumberEdit(book.Row,"100","10",true);book.Apply();
Check("a typed percentage actually stores and saves",book.Saves==1&&book.Writes==1&&book.Saved==.10f);
book.Step(1);
Check("one real increase is pending",book.draft.Pending==1&&book.Display=="15%"&&book.LastStepIs(book.Row,1));
book.Step(-1);
Check("the printed value returns to ten percent",book.Display=="10%");
Check("opposite clicks clear the pending badge",book.draft.Pending==0);
book.Apply();
Check("returning to the saved value leaves Apply disabled",book.Writes==1&&book.Saves==1&&book.Saved==.10f);

if(args.Contains("--roundtrip"))return failures==0?0:1;

foreach(float saved in new[]{.07f,MathF.BitIncrement(.1f)}){
    var legacy=new BookHost(saved,.05f);
    for(int i=0;i<6;i++)legacy.Step(1);
    for(int i=0;i<6;i++)legacy.Step(-1);
    Check(FormattableString.Invariant($"opposite multi-click travel restores exact saved bits for {saved:R}"),
          BitConverter.SingleToInt32Bits(legacy.draft.Get(legacy.Row.Id))==BitConverter.SingleToInt32Bits(saved)&&legacy.draft.Pending==0);
}
var boundary=new BookHost(.98f,.05f);
boundary.Step(1);
Check("clamping reaches the upper limit",boundary.draft.Get("amount")==1);
boundary.Step(-1);
Check("leaving a clamped bound steps from that bound",boundary.draft.Get("amount")==.95f&&boundary.draft.Pending==1);
boundary.Apply();
Check("a genuine net edit writes exactly once",boundary.Saved==.95f&&boundary.Saves==1);
var integer=new BookHost(2,1,1,4,1);integer.Step(-1);integer.Step(1);
Check("integer step rows retain their original behavior",integer.draft.Get("amount")==2&&integer.draft.Pending==0);

var typed=new BookHost(.1f,.05f);
typed.Step(1);typed.draft.Set("amount",.35f);typed.Step(1);
Check("stepping after a direct edit uses the new value",typed.draft.Get("amount")==.4f);
typed.draft.Undo();typed.Step(1);
Check("stepping after Undo resumes at the saved value",typed.draft.Get("amount")==.15f);
typed.draft.Set("amount",MathF.BitIncrement(.1f));typed.Apply();
Check("a deliberate one-ULP direct edit still saves",typed.Writes==1&&typed.Saves==1&&typed.Saved==MathF.BitIncrement(.1f));
return failures==0?0:1;
