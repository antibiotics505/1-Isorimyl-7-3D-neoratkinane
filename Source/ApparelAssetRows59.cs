using System.Text.Json;

namespace RatkinFacePlaybackTest;

internal static class ApparelAssetRows59 {
 internal static void Read(string pack,string file,Action<JsonElement> load){
  if(!File.Exists(file))return;
  string origin=pack+"/"+Path.GetFileName(file);
  try{
   using var document=JsonDocument.Parse(File.ReadAllText(file));
   if(document.RootElement.ValueKind!=JsonValueKind.Array)
    throw new InvalidDataException("Expected an array of apparel records.");
   int row=0;
   foreach(var element in document.RootElement.EnumerateArray()){
    string record=origin+"/"+(++row);
    try{
     if(element.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Expected an object for this apparel record.");
     if((element.TryGetProperty("defName",out var id)||element.TryGetProperty("id",out id))&&id.ValueKind==JsonValueKind.String)
      record+="/"+id.GetString();
     load(element);
    }catch(Exception fault) when(BadAsset(fault)){
     AssetCompatibility.Fault("apparel asset",record,fault);
    }
   }
  }catch(Exception fault) when(BadAsset(fault)){
   AssetCompatibility.Fault("apparel asset",origin,fault);
  }
 }

 static bool BadAsset(Exception fault)=>fault is InvalidDataException or IOException or UnauthorizedAccessException or JsonException or
  ArgumentException or InvalidOperationException or KeyNotFoundException or OverflowException or FormatException or IndexOutOfRangeException;
}
