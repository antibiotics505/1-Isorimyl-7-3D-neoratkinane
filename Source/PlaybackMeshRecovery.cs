using System.IO.Compression;
using System.Security.Cryptography;

namespace RatkinFacePlaybackTest;

// The animation cache addresses vertices by numerical index. A replacement body,
 // mesh of equal length or nearest vertex would produce incorrect deformations.
internal static class PlaybackMeshRecovery {
 internal const string Archive="mesh-recovery.zip";
 internal sealed record Binding(string File,string Name,string Anchor,int Bytes,string Sha256);
 static readonly Binding[] bindings={
  new("body-skin-review.bin","Body_FINAL_UNCHANGED","body",229928,"C13150CADDF526B5FFBFB54D90E8B7ED6486A432E665CF1D18FCD96FA1FFFC1E"),
  new("mesh-01.bin","Eye_Sclera_L","head",5924,"C0153E1F26C1C7ED85F662974032D2D514E0FEDCD78F4851AC3A842D34BF6244"),
  new("mesh-02.bin","Iris_Module_L","head",16568,"B76A5A72ADA12C01932C5FB05934908E39E4C02BC2EAE1ED21B421EB0678570A"),
  new("mesh-03.bin","Brow_Module_L","head",56408,"37CA1CCC6DC96C12D50339EF1F7EF6507AFF21A2AC756A916A451AAAEE35231A"),
  new("mesh-04.bin","Lash_Upper_L","head",28648,"686B4F2F6502C77A9A975C876DE372E764F461477F393FF7C47A6ED984FE15A7"),
  new("mesh-05.bin","Eye_Corner_L","head",16316,"D09BBEA0BB9936688176C81D5966F7CBDA200E5087FFA87586EDE974008D02A1"),
  new("mesh-06.bin","Iris_Module_R","head",16568,"1293C95CAF9CB83154BAECA090317D63783BFB70704687EF29DC0449295FB2A8"),
  new("mesh-07.bin","Eye_Sclera_R","head",5924,"18A8A208C4DF77CD8BE8FFDBACD6B2A4AC13669E76DCA6D617AD4892CB488EBE"),
  new("mesh-08.bin","Lash_Upper_R","head",28648,"1A6834D787940AED9247789ADCF0C61580A0AE223E81907F71DF79018E88F58E"),
  new("mesh-09.bin","Eye_Corner_R","head",16316,"BCD19140EEC0487DA8BC84BCCB3B3AECD67EB7233C9B7EE12A1B406885ED4AFC"),
  new("mesh-10.bin","Brow_Module_R","head",56408,"7E621864D5AC2CCD3AA02E6FA46F3A43BA9F1550CBCF2C7775071FF559C0D2F1"),
  new("mesh-11-seam42.bin","Head_Skin","head",9339896,"68B6D8541158101CFCC1B0326DA2764E623ED34F643040FFAD053245D7FF86FD"),
  new("mesh-12.bin","Neck_Interface","head",4004,"71552CE14F5B4D66FD4B8EACB0DA7C666607D9B405047F1FB87BA42202638A61"),
  new("mesh-13.bin","Mouth_Module","head",1387072,"C93D9B72EE9775E59A799C6232B139FECBA89EF708762605FC43A62E73CDA116"),
  new("mesh-14.bin","FX_TearPool_L","head",2708,"F6C0CC795DE048A02086F989B4D2B51825C6C4980B94903FF608EC8ABD1778EE"),
  new("mesh-15.bin","FX_TearGlint_L","head",2708,"09B02A7C33139198F7AA1FDEC516CDE05F80D5A917634488CEE4EC37B178DF68"),
  new("mesh-16.bin","FX_TearTrail_L","head",8468,"F495246F0C65A5FF8392BBFB6AFAE789284EE7B76F8F2D8609C88B82C54825A7"),
  new("mesh-17.bin","FX_TearBead_L","head",8144,"2887C17D445F697CCC87709718D3CF545B3379A072067F5EB8D8823A56EFC623"),
  new("mesh-18.bin","FX_TearPool_R","head",2708,"FEFE9FB0A5641AF9C1A960690914D0EC2A2EE9FD4CC3A68BE55F014C73BD2470"),
  new("mesh-19.bin","FX_TearGlint_R","head",2708,"38DD24AEE4E808B924E5C6733AFBCDEFB5C4F3759C35E189C11159B08BA757AF"),
  new("mesh-20.bin","FX_TearTrail_R","head",8468,"2A74DFBABE81140A9B78D6EDD38ED6D85C4052B0F2F840B2DCBFEC73A044AD16"),
  new("mesh-21.bin","FX_TearBead_R","head",8144,"C35846E1922BADCB9512A779C07A1D78A2586642291D566C0C51A8C61CBF38FD"),
  new("mesh-22.bin","FX_SweatOutline_L","head",5732,"CD1E8CF3DBEC9BF5125CD3C2C0B9D44578524EFD18DE748A31286DC96317B475"),
  new("mesh-23.bin","FX_SweatFill_L","head",5732,"3E6ECCCF7A12995E93A4B28F3F34FB011B6E3F6633455D106A3C5CEEE793E71A"),
  new("mesh-24.bin","FX_SweatShine_L","head",1268,"24C125B432FB50065DB96CCCC7BEF89423847ED2E19AAA7E0D87803EBB025F7C"),
  new("mesh-25.bin","FX_SweatOutline_R","head",5732,"5EE4BCF5633CC4927E6629C69B62B77EB4BA1FDCCC8DCF7E6D9570278C06A914"),
  new("mesh-26.bin","FX_SweatFill_R","head",5732,"8AB2DF2BC75C85FAE29F2EAC7BD5DEFF1ADC78B80FDBEC4F19F7874A904D941E"),
  new("mesh-27.bin","FX_SweatShine_R","head",1268,"C5305D08F684BB00109110714B9107D106AB6E9BCE49CB85CF65DA5D8E48BFE8"),
  new("mesh-28.bin","FX_SweatOutline_R_small","head",5732,"611DA55505B97656D1625DA5BE785AD8992741215428631CA073C77B6C1C167A"),
  new("mesh-29.bin","FX_SweatFill_R_small","head",5732,"0E737F1FBDF1BB3DF57DB48C7C46CABA0EDCD111BE4DE229FBA50EF9948E8115"),
  new("mesh-30.bin","FX_SweatShine_R_small","head",1268,"642FD79EF905AC1B3AD4CB1347299C1E1AC091F306C099950FAB11011EE5B454"),
  new("mesh-31.bin","FX_StressStroke_0","head",4148,"A32562C4D10E8F8C7B04D19CB62C702D3AA5B265B7BC3B6058A3F2F8FADE09E1"),
  new("mesh-32.bin","FX_StressStroke_1","head",4148,"0AAD4E1D6D88C35582135DFC16A7E1493712A95DB846196E81E6DC42D8EFEDD2"),
  new("mesh-33.bin","FX_StressStroke_2","head",4148,"8599883DC5436C1604808867B53768FDF8548C6077E02CB4C5F2006E1635D52B"),
  new("mesh-34.bin","FX_StressStroke_3","head",4148,"D6170476F7E032EE30E4A6721EBD9136D6C7647ACA6FFB02C6FA121F2C156C5F"),
  new("mesh-35.bin","Left sphere hand","body",31664,"AE2933A5340A84BD388F676FAB7F39358F363A4157A43E6E52491F6EB7F766C7"),
  new("mesh-36.bin","Left hand dark outline","body",31664,"5F978675DFF7F3A37B974077640ED842B23B12D1CB1297D05556408859102BBB"),
  new("mesh-37.bin","Right sphere hand","body",31664,"5DD086C19CF0260A2F3A5F14862EDEAD76760234F1098DAED81143516D866D21"),
  new("mesh-38.bin","Right hand dark outline","body",31664,"63DA9FAC7E3FF7EBB7E2B3CB3457F6755B6A81ADEDC24765007C2C78FFD082F2"),
  new("mesh-39.bin","Ear_Module_L","head",155948,"B3671120E8FAC6808220EAA53F78BCE038B5883F94D2E98CD86B485204FB198B"),
  new("mesh-40.bin","Ear_Module_R","head",180812,"584B4A32907A4F49222C86002CAE5B48273E2B2D20ACABFD43AF8DDA67C1C2E7"),
  new("mesh-41.bin","Hair_Module","head",1285676,"0F2703A4684725DE1FC73F43843E793856887242571D89C335A61FC2929E9A6A"),
 };
 internal static Binding For(ModulePart p){
  if((uint)p.meshId>=(uint)bindings.Length)return null;
  var binding=bindings[p.meshId];
  return p.file==binding.File&&p.name==binding.Name&&p.anchor==binding.Anchor?binding:null;
 }
 static bool Verified(Stream stream,Binding binding){
  if(stream.Length!=binding.Bytes)return false;
  bool matches=string.Equals(Convert.ToHexString(SHA256.HashData(stream)),binding.Sha256,StringComparison.Ordinal);
  stream.Position=0;
  return matches;
 }
 internal static Stream Open(string directory,ModulePart p){
  string path=Path.Combine(directory,p.file);
  var binding=For(p);if(binding==null)return File.OpenRead(path);
  FileStream primary=null;
  try{
   primary=File.OpenRead(path);
   if(Verified(primary,binding)){var ready=primary;primary=null;return ready;}
  }catch(IOException){}catch(UnauthorizedAccessException){}
  finally{primary?.Dispose();}
  // Opening and decompressing the recovery archive is strictly a failure path.
  using var archive=ZipFile.OpenRead(Path.Combine(directory,Archive));
  var entry=archive.GetEntry(binding.File);
  if(entry?.Length!=binding.Bytes)throw new InvalidDataException("Invalid recovery entry "+binding.File);
  var restored=new MemoryStream(binding.Bytes);
  try{
   using var input=entry.Open();input.CopyTo(restored);restored.Position=0;
   if(!Verified(restored,binding))throw new InvalidDataException("Invalid recovery checksum "+binding.File);
   AssetCompatibility.Note("mesh",binding.File,Archive+"/"+binding.File);
   return restored;
  }catch{restored.Dispose();throw;}
 }
}
