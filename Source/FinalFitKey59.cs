using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using UnityEngine;
using Verse;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
    // Keys describe the renderer inputs for a registered race; no world, map, Thing or pawn id.
    static readonly ConditionalWeakTable<Part,string> finalPartDigests=new();
    static readonly ConditionalWeakTable<string,string> finalRuleDigests=new();

    static string DigestFinal(Action<BinaryWriter> write){
        using var stream=new MemoryStream();
        using var writer=new BinaryWriter(stream,Encoding.UTF8,true);
        write(writer);writer.Flush();
        return Convert.ToHexString(SHA256.HashData(stream.GetBuffer().AsSpan(0,(int)stream.Length)));
    }

    static string FinalRuleDigest(string rule)=>string.IsNullOrEmpty(rule)?"":finalRuleDigests.GetValue(rule,
        v=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(v))));

    static void FinalVector(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}

    // The canonical source fingerprint covers native indices and UV channels. The managed
    // contact/crop solvers also consume Part.Topology, which need not equal native indices.
    internal static string FinalTopologyDigest(int[][] topology){
        using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> count=stackalloc byte[4];
        foreach(var slot in topology){
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(count,slot.Length);h.AppendData(count);
            if(BitConverter.IsLittleEndian)h.AppendData(MemoryMarshal.AsBytes(slot.AsSpan()));
            else foreach(int i in slot){System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(count,i);h.AppendData(count);}
        }
        return Convert.ToHexString(h.GetHashAndReset());
    }

    internal static void PrimeFinalTopology(Part part,string digest)=>finalPartDigests.GetValue(part,_=>digest);

    internal static void PrewarmPartDigests(Part part){
        if(part==null)return;
        ClothingFitCache59.Fingerprint(part);
        finalPartDigests.GetValue(part,p=>FinalTopologyDigest(p.Topology));
        if(downedParts.TryGetValue(part,out var down)&&down!=null){
            ClothingFitCache59.Fingerprint(down);
            finalPartDigests.GetValue(down,p=>FinalTopologyDigest(p.Topology));
        }
    }

    static void FinalPart(BinaryWriter w,Part part){
        w.Write(part!=null);
        if(part==null)return;
        w.Write(ClothingFitCache59.Fingerprint(part));
        w.Write(finalPartDigests.GetValue(part,p=>FinalTopologyDigest(p.Topology)));
        w.Write(part.Name??part.mesh?.name??"");var b=part.CachedBounds;FinalVector(w,b.min);FinalVector(w,b.max);
        w.Write(FollowsBreast(part));
    }

    static void FinalSource(BinaryWriter w,Part part){
        FinalPart(w,part);
        Part down=null;
        if(part!=null)downedParts.TryGetValue(part,out down);
        FinalPart(w,down);
    }

    static readonly string finalRuntimeCompatibility=DigestFinal(w=>{
        w.Write("Ratkin final standing geometry/1");
        w.Write(CacheCompatibility59.FinalOutfitVersion);
        w.Write(CacheCompatibility59.SharedSolverVersion);
        w.Write(CacheCompatibility59.BodySurfaceVersion);
        w.Write(CacheCompatibility59.StrapContactVersion);
        w.Write(CacheCompatibility59.StrapLiningVersion);
        w.Write(CacheCompatibility59.DrapeSheetVersion);
        w.Write(CacheCompatibility59.PanelSolverVersion);
        w.Write(ClothingFitCache59.SolverRevision);
        w.Write(PanelFitKernel59.Revision);
    });

    static string FinalRuntimeCompatibility()=>finalRuntimeCompatibility;

    static void FinalMaterials(BinaryWriter w,GarmentSurface59.Definition[] surfaces,Material[] slots,Material fallback,bool multi){
        w.Write(surfaces?.Length??-1);
        if(surfaces!=null)foreach(var s in surfaces){
            w.Write(s.material??"");w.Write(s.opacity);
        }
        if(!multi)return;
        w.Write(slots?.Length??-1);
        void MaterialFlags(Material material){
            w.Write(IsOpaqueCoverMaterial(material,false));
            w.Write(IsOpaqueCoverMaterial(material,true));
        }
        if(slots==null)MaterialFlags(fallback);else foreach(var material in slots)MaterialFlags(material);
    }

    static string FinalFitKey(string shape,Part baseBody,IReadOnlyList<ThingDef> definitions,bool baby,bool child){
        var race=BodyProfile53.ClothingRace;
        if(race==null||baseBody==null||definitions.Count==0)return null;
        foreach(var d in definitions)if(d?.apparel==null||!assets.ContainsKey(d.defName))return null;
        return DigestFinal(w=>{
            w.Write(FinalRuntimeCompatibility());w.Write(race.modContentPack?.PackageId??"");w.Write(race.defName);
            w.Write(race.race?.body?.defName??"");w.Write(shape);w.Write(baby);w.Write(child);
            w.Write(AutomaticClothingFit59.ForceForReview);w.Write(HandPoses.CollisionRadius);w.Write(HandPoses.HeadOverhang);
            w.Write(ChildBody57.ElasticSpace.m11);
            FinalSource(w,baseBody);FinalPart(w,HandPoses.BaseBody);
            FinalPart(w,BodyVariants53.ReferenceBody("Thin")); // Actual reference mesh used by SeparateCrown.
            w.Write(definitions.Count);
            foreach(var def in definitions){
                var a=ForShape(assets[def.defName],shape);
                w.Write(def.defName);w.Write(def.modContentPack?.PackageId??"");w.Write(a.FinalDefinition??"");
                w.Write(a.FitType??"");w.Write(a.YieldingCloth);w.Write(a.FoldedHands);w.Write(a.Mount!=null);if(a.Mount!=null)w.Write(a.Mount.StowedSlotIdentity);
                w.Write(a.CoveredTailRoot.HasValue);w.Write(a.CoveredTailRoot??false);
                w.Write(def.apparel.layers.Count);foreach(var layer in def.apparel.layers){w.Write(layer.defName);w.Write(layer.drawOrder);}
                w.Write(def.apparel.bodyPartGroups.Count);foreach(var group in def.apparel.bodyPartGroups)w.Write(group.defName);
                w.Write(FittingLayer(a,def,a.Fits.GetValueOrDefault(shape)));
                w.Write(IsWornAttachment(def));w.Write(HeadwearRuntime59.FinalRule(def.defName));
                w.Write(FinalRuleDigest(AutomaticClothingFit59.RuleIdentity(def.defName,shape)));
                FinalSource(w,a.Fits.GetValueOrDefault(shape));FinalSource(w,a.BaseModel);
                FinalSource(w,AutomaticClothingFit59.UnwornSource(def.defName,shape));FinalSource(w,a.WornBodies.GetValueOrDefault(shape));
                var skin=a.Surfaces.GetValueOrDefault(shape,a.Surface);
                bool inspectOpacity=definitions.Count>1||HeadwearRuntime59.CanSelectShell(def);
                FinalMaterials(w,a.SurfaceDefinitions,a.MaterialSlots,skin,inspectOpacity);
                w.Write(a.FitBases.Length);
                foreach(var choice in a.FitBases){
                    w.Write(choice.Id);w.Write(choice.CoveredTailRoot.HasValue);w.Write(choice.CoveredTailRoot??false);
                    FinalSource(w,choice.Fits.GetValueOrDefault(shape));
                    FinalMaterials(w,choice.SurfaceDefinitions??a.SurfaceDefinitions,choice.MaterialSlots??a.MaterialSlots,choice.Surface??skin,inspectOpacity);
                }
            }
        });
    }
}
