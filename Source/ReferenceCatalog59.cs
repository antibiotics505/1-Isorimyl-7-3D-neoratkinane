using System.Numerics;
using RatkinFacePlaybackTest.ClothingCache;
using Verse;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
    internal sealed class WarmCatalog:IClothingWarmCatalog59 {
        internal static ThingDef Race=>DefDatabase<ThingDef>.GetNamedSilentFail("Ratkin");
        public bool Ready=>PlaybackMod.Ready&&BodyProfile53.IsRace(Race);
        public BodyDef BodyFor(string shape)=>BodyVariants53.ReferenceBody(shape)!=null?Race?.race?.body:null;
        readonly Dictionary<BodyPartGroupDef,int> regions=new();
        public IEnumerable<Garment> DescribeLoaded(ThingDef def) {
            if(!assets.TryGetValue(def.defName,out var asset)||def.apparel==null||!AlienRace.RaceRestrictionSettings.CanWear(def,Race))yield break;
            ulong zones=0;
            foreach(var group in def.apparel.bodyPartGroups){
                if(!regions.TryGetValue(group,out var region))regions[group]=region=regions.Count;
                zones|=1UL<<Math.Min(63,region);
            }
            var shapes=asset.Fits.Keys.Concat(asset.PriorFits?.Keys.AsEnumerable()??Enumerable.Empty<string>())
                .Concat(AutomaticClothingFit59.SourceShapes(def.defName))
                .Concat(asset.BaseModel==null?Enumerable.Empty<string>():BodyVariants53.ClothingShapes).Distinct();
            foreach(string shape in shapes){
                var stage=shape=="Child"?DevelopmentalStage.Child:DevelopmentalStage.Adult;
                if(!def.apparel.developmentalStageFilter.HasFlag(stage)||BodyFor(shape)==null)continue;
                var active=ForShape(asset,shape);
                var part=active.Fits.GetValueOrDefault(shape)??AutomaticClothingFit59.UnwornSource(def.defName,shape)??active.BaseModel;
                if(part?.anchor!="body"||active.Mount!=null)continue;
                var b=part.mesh.bounds;
                yield return new(def.defName,shape,FittingLayer(active,def),zones,
                    new(PanelFitKernel59.ToNumber(b.min),PanelFitKernel59.ToNumber(b.max)),part.Topology.Sum(t=>t.Length/3));
            }
        }
        static FitSelection SelectionFor(OutfitKey key){
            var visible=ApparelVisibility59.VisibleIds(key.OrderedDefs.Split('\n'));
            var defs=visible.Select(DefDatabase<ThingDef>.GetNamedSilentFail).ToArray();
            if(defs.Any(d=>d?.apparel==null)||visible.Any(n=>!assets.ContainsKey(n)))return null;
            return new FitSelection(key.Shape,visible,defs,null,BodyVariants53.ReferenceBody(key.Shape),true);
        }
        public string Signature(FitSlot slot){
            if(slot.Context!="standing")return null;
            if(slot.Outfit.OrderedDefs.Split('\n').Any(n=>DefDatabase<ThingDef>.GetNamedSilentFail(n)==null))return "";
            var selected=SelectionFor(slot.Outfit);
            var row=selected?.Rows.FirstOrDefault(r=>r.Name==slot.Target&&(slot.Index<0||r.Index==slot.Index));
            return row!=null&&selected.Body!=null&&!selected.SelectFromSolvedLower?selected.Receipt(slot.Outfit,row).Signature:"";
        }
        public IClothingWarmPlan59 Plan(OutfitKey key) {
            var names=key.OrderedDefs.Split('\n');
            if(!names.Any(n=>AutomaticClothingFit59.CanFitPanels(n,key.Shape)))return null;
            var selection=SelectionFor(key);if(selection==null||selection.SelectFromSolvedLower)return null;
            // Every lower result must be available before snapshotting an upper.
            // A solver without a detached contract still runs on the existing wear path.
            var supports=new List<double>();
            int needed=0;
            foreach(var row in selection.Ordered){
                if(row.Automatic(key.Shape,supports.Count(layer=>layer<row.Layer))){
                    if(!AutomaticClothingFit59.CanFitPanels(row.Name,key.Shape)||row.SolverSource(key.Shape)==null)return null;
                    needed++;
                }
                if(row.Supports(row.Materialized(key.Shape,selection.Body)??row.SolverSource(key.Shape)))supports.Add(row.Layer);
            }
            return needed==0?null:new WarmLayers(key,selection);
        }
    }
    sealed record FitRow(int Index,string Name,Asset Asset,FitBasis Choice,Part Part,double Layer,bool SupportForCover=false) {
        public bool Generic=>Asset.BaseModel!=null&&Part==null;
        public bool? Covered=>Choice?.CoveredTailRoot??Asset.CoveredTailRoot;
        public string VariantId=>Choice?.Id??"base";
        public bool UsesFitBasisForProfile(string shape)=>Choice!=null&&
            AutomaticClothingFit59.UnwornSource(Name,shape) is { } source&&Part.SameImmutableTopology(source);
        public Part SolverSource(string shape)=>UsesFitBasisForProfile(shape)?Part:AutomaticClothingFit59.UnwornSource(Name,shape);
        public Part Materialized(string shape,Part body)=>Part??(Generic?FitBaseModel(Asset,body):null);
        public bool Supports(Part part)=>part?.anchor=="body"&&Asset.Mount==null;
        public bool Automatic(string shape,int lower)=>!HeadwearRuntime59.Has(Name)&&AutomaticClothingFit59.Has(Name,shape)&&
            (Part==null||AutomaticClothingFit59.ForceForReview||(lower>0||SupportForCover)&&(Choice==null||UsesFitBasisForProfile(shape)));
    }
    // Extents only rank immutable starting meshes. The ordinary solver still
    // resolves contact, visibility and pose using the actual surfaces.
    // Require support in the same vertical band; mounted items never qualify.
    static float SupportFitCost(UnityEngine.Bounds cover,UnityEngine.Bounds support){
        if(cover.max.y<support.min.y||cover.min.y>support.max.y||cover.max.x<support.min.x||cover.min.x>support.max.x||
           cover.max.z<support.min.z||cover.min.z>support.max.z)return float.PositiveInfinity;
        if(cover.min.x>support.min.x||cover.max.x<support.max.x||cover.min.z>support.min.z||cover.max.z<support.max.z)
            return float.PositiveInfinity;
        return cover.size.x*cover.size.z;
    }
    static FitBasis SelectFitBasis(Asset asset,string shape,Part original,IReadOnlyList<Part> lower){
        if(original==null||original.anchor!="body"||asset.Mount!=null||asset.FitBases.Length==0||lower.Count==0)return null;
        var bounds=original.mesh.bounds;
        UnityEngine.Bounds? support=null;
        foreach(var part in lower){
            var contact=part.mesh.bounds;
            if(!bounds.Intersects(contact))continue;
            if(support is { } union){union.Encapsulate(contact);support=union;}
            else support=contact;
        }
        if(support is not { } occupied||float.IsFinite(SupportFitCost(bounds,occupied)))return null;
        FitBasis best=null;float cost=float.PositiveInfinity;
        foreach(var basis in asset.FitBases){
            if(!basis.Fits.TryGetValue(shape,out var part))continue;
            float candidate=SupportFitCost(part.mesh.bounds,occupied);
            if(candidate<cost){best=basis;cost=candidate;}
        }
        return best??SelectLocalFitBasis(asset,shape,original,lower);
    }

    // A neck covering or short overskirt cannot enclose the lower garment's
    // sleeves or hem. Compare only actual contact in the original piece's
    // own coverage and rank starts by the correction they would require.
    static FitBasis SelectLocalFitBasis(Asset asset,string shape,Part original,IReadOnlyList<Part> lower){
        var bounds=original.mesh.bounds;
        var supports=lower.Where(part=>bounds.Intersects(part.mesh.bounds)).Select(AutomaticClothingFit59.Envelope).ToArray();
        var baseline=AutomaticClothingFit59.Envelope(original);
        var constraints=new List<(UnityEngine.Vector3 Ray,float Support,float Original)>();
        const int heights=12, angles=48;
        for(int y=0;y<heights;y++)for(int angle=0;angle<angles;angle++){
            float height=bounds.min.y+bounds.size.y*(y+.5f)/heights;
            float radians=MathF.Tau*angle/angles;
            var ray=new UnityEngine.Vector3(MathF.Sin(radians),height,MathF.Cos(radians));
            float originalRadius=baseline.SurfaceRadius(ray);
            if(originalRadius==0)continue;
            float support=0;
            foreach(var lowerSurface in supports)support=Math.Max(support,lowerSurface.SurfaceRadius(ray));
            if(support>0)constraints.Add((ray,support,originalRadius));
        }
        if(constraints.Count==0)return null;
        static float Pressure(float gap)=>gap<0?4*gap*gap:gap*gap;
        float best=constraints.Sum(point=>Pressure(point.Original-point.Support));
        FitBasis result=null;
        foreach(var variant in asset.FitBases){
            if(!variant.Fits.TryGetValue(shape,out var part))continue;
            var surface=AutomaticClothingFit59.Envelope(part);
            float candidate=0;
            foreach(var point in constraints){
                float radius=surface.SurfaceRadius(point.Ray);
                // Preserve the original exposed coverage. With no candidate
                // surface inside the support, assign the original pressure:
                // dropping hidden geometry does not improve the fit score.
                if(radius==0&&point.Original>=point.Support){candidate=float.PositiveInfinity;break;}
                candidate+=Pressure((radius==0?point.Original:radius)-point.Support);
            }
            if(candidate<best){
                best=candidate;
                result=variant;
            }
        }
        return result;
    }

    sealed class FitSelection {
        public readonly FitRow[] Rows,Ordered;
        public readonly Part Body;
        public readonly Asset BodyAsset;
        public readonly bool SelectFromSolvedLower;
        public FitReceipt Receipt(OutfitKey outfit,FitRow target){
            using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);
            writer.Write(ClothingFitCache59.SolverRevision);
            FitEngineIdentity59.AppendTo(writer);
            writer.Write(ClothingFitCache59.Fingerprint(Body));
            var supports=new List<double>();
            foreach(var row in Ordered){
                if(row.Index!=target.Index&&row.Layer>=target.Layer)continue;
                int below=0;
                foreach(double layer in supports)if(layer<row.Layer)below++;
                bool automatic=row.Automatic(outfit.Shape,below);
                var source=automatic?row.SolverSource(outfit.Shape):row.Materialized(outfit.Shape,Body);
                bool adds=row.Supports(source);
                if(adds||row.Index==target.Index){
                    writer.Write(row.Name);
                    writer.Write(row.Layer);
                    writer.Write(row.VariantId);writer.Write(automatic);
                    writer.Write(source==null?"":ClothingFitCache59.Fingerprint(source));
                    if(automatic){
                        writer.Write(row.Covered??AutomaticClothingFit59.Constraints(row.Name).coveredTailRoot);
                        writer.Write(AutomaticClothingFit59.RuleIdentity(row.Name,outfit.Shape));
                        if(AutomaticClothingFit59.CanFitPanels(row.Name,outfit.Shape))writer.Write(PanelFitKernel59.Revision);
                    }
                }
                if(row.Index==target.Index)break;
                if(adds)supports.Add(row.Layer);
            }
            writer.Flush();
            var visible=ApparelVisibility59.VisibleIds(outfit.OrderedDefs.Split('\n'));
            int occurrence=0;
            for(int i=0;i<Rows.Length&&i<target.Index;i++)if(Rows[i].Name==target.Name)occurrence++;
            int canonicalIndex=-1;
            for(int i=0;i<visible.Length;i++){
                if(visible[i]==target.Name&&occurrence--==0){canonicalIndex=i;break;}
            }
            return new(new(outfit,target.Name,"standing",canonicalIndex),Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream.GetBuffer().AsSpan(0,checked((int)stream.Length)))));
        }
        public FitSelection(string shape,string[] styles,ThingDef[] original,bool[] replaced,Part baseBody,bool useWornBodies){
            Body=baseBody;
            Rows=new FitRow[styles.Length];
            for(int i=0;i<Rows.Length;i++){
                var asset=ForShape(assets[styles[i]],shape);
                var source=asset.Fits.GetValueOrDefault(shape);
                Rows[i]=new(i,styles[i],asset,null,source,FittingLayer(asset,original[i],source));
            }
            Ordered=Rows.OrderBy(row=>row.Layer)
                .ThenBy(row=>(row.Part??row.Asset.BaseModel??row.SolverSource(shape)) is { } source?
                    ClothingFitCache59.Fingerprint(source):"",StringComparer.Ordinal).ToArray();
            if(useWornBodies&&baseBody?.mesh.name.StartsWith("Body53_")==true){
                BodyAsset=Ordered.Where(row=>replaced?[row.Index]!=true&&row.Asset.WornBodies.ContainsKey(shape))
                    .OrderByDescending(row=>row.Layer)
                    .ThenBy(row=>ClothingFitCache59.Fingerprint(row.Asset.WornBodies[shape]),StringComparer.Ordinal)
                    .FirstOrDefault()?.Asset;
                Body=BodyAsset?.WornBodies[shape]??baseBody;
            }
            // Rigid panels participate in initial material fitting when a
            // yielding covering slot intersects them, even if they sit
            // directly on the body with no lower garment as support.
            for(int i=0;i<Ordered.Length;i++){
                var row=Ordered[i];
                if(row.Part==null||!AutomaticClothingFit59.HasRigidPanelProfile(row.Name,shape))continue;
                if(Ordered.Skip(i+1).Any(upper=>upper.Layer>row.Layer&&(upper.Asset.YieldingCloth||
                    upper.Asset.SurfaceDefinitions?.Any(surface=>OpaqueCloth(surface.material)&&surface.opacity==1)==true)&&
                    upper.Asset.Mount==null&&(upper.Part??upper.Asset.BaseModel) is { } part&&
                    row.Part.mesh.bounds.Intersects(part.mesh.bounds)))
                    Ordered[i]=Rows[row.Index]=row with {SupportForCover=true};
            }
            SelectFromSolvedLower=Ordered.Any(row=>row.Generic&&
                Ordered.Any(upper=>upper.Layer>row.Layer&&upper.Asset.FitBases.Length>0));
            if(SelectFromSolvedLower||!Ordered.Any(row=>row.Asset.FitBases.Length>0))return;
            var lower=new List<Part>();
            for(int i=0;i<Ordered.Length;){
                int next=i;
                // Equal layers cannot supply geometry to one another.
                for(;next<Ordered.Length&&Ordered[next].Layer==Ordered[i].Layer;next++){
                    var row=Ordered[next];
                    if(replaced?[row.Index]==true)continue;
                    var initial=row.Part??AutomaticClothingFit59.UnwornSource(row.Name,shape)??row.Asset.BaseModel;
                    if(SelectFitBasis(row.Asset,shape,initial,lower) is { } basis)
                        Ordered[next]=Rows[row.Index]=row with {Choice=basis,Part=basis.Fits[shape]};
                }
                for(;i<next;i++){
                    var row=Ordered[i];
                    var part=row.Part??AutomaticClothingFit59.UnwornSource(row.Name,shape)??(row.Generic?FitBaseModel(row.Asset,Body):null);
                    if(row.Supports(part))lower.Add(part);
                }
            }
        }
    }
    sealed class WarmLayers(OutfitKey key,FitSelection selection):IClothingWarmPlan59 {
        readonly List<(double Layer,Part Part)> lower=new();
        int next;
        FitInput pending;
        public FitInput Next(WorkResult? previous){
            if(pending!=null){
                var prior=selection.Ordered[next-1];
                var result=AutomaticClothingFit59.InstallPanelFit(pending,prior.SolverSource(key.Shape),previous.Value);
                if(!result.Pass)throw new InvalidDataException("Unusable lower fit");
                if(prior.Supports(result.Part))lower.Add((prior.Layer,result.Part));
                pending=null;
            }
            while(next<selection.Ordered.Length){
                var row=selection.Ordered[next++];
                var supports=lower.Where(prior=>prior.Layer<row.Layer).Select(prior=>prior.Part).ToArray();
                if(row.Automatic(key.Shape,supports.Length)){
                    var covered=row.Covered??AutomaticClothingFit59.Constraints(row.Name).coveredTailRoot;
                    if(!AutomaticClothingFit59.TryCreatePanelInput(row.Name,key.Shape,selection.Body,supports,row.SolverSource(key.Shape),
                        covered,key,row.VariantId,out pending))throw new InvalidDataException("Selected source is incompatible");
                    pending=pending with {Receipt=selection.Receipt(key,row)};
                    return pending;
                }
                var placed=row.Materialized(key.Shape,selection.Body);
                if(row.Supports(placed))lower.Add((row.Layer,placed));
            }
            return null;
        }
    }
}
static partial class AutomaticClothingFit59 {
    internal static bool HasRigidPanelProfile(string def,string shape)=>labels.ContainsKey((def,shape));
    internal static int[] PanelGroups(string def,string shape,Part part)=>
        sources.TryGetValue((def,shape),out var source)&&SamePanelLayout(part,source)
        ?labels.GetValueOrDefault((def,shape)):null;
    internal static IEnumerable<string> SourceShapes(string def)=>sources.Keys.Where(k=>k.Item1==def).Select(k=>k.Item2);
}
