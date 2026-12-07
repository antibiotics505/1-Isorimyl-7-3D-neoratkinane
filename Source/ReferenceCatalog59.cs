using System.Numerics;
using RatkinFacePlaybackTest.ClothingCache;
using Verse;

namespace RatkinFacePlaybackTest;

static partial class Clothing59 {
    internal sealed class WarmCatalog:IClothingWarmCatalog59 {
        internal static ThingDef Race=>BodyProfile53.ClothingRace;
        public bool Ready=>PlaybackMod.Ready&&BodyProfile53.IsRace(Race);
        public bool SlotsAllow(ThingDef item,ThingDef other)=>SharedApparel.CanShareSlots(Race,item,other);
        public BodyDef BodyFor(string shape)=>BodyVariants53.Has(shape)?Race?.race?.body:null;
        readonly Dictionary<BodyPartGroupDef,int> regions=new();
        public IEnumerable<Garment> DescribeLoaded(ThingDef def) {
            if(!assets.TryGetValue(def.defName,out var asset)||def.apparel==null||!SlotsAllow(def,null)||!AlienRace.RaceRestrictionSettings.CanWear(def,Race))yield break;
            ulong zones=0;
            foreach(var group in def.apparel.bodyPartGroups){
                if(!regions.TryGetValue(group,out var region))regions[group]=region=regions.Count;
                zones|=1UL<<Math.Min(63,region);
            }
            var shapes=asset.Fits.Keys.Concat(asset.PriorFits?.Keys.AsEnumerable()??Enumerable.Empty<string>())
                .Concat(asset.FitBases.SelectMany(basis=>basis.Fits.Keys))
                .Concat(AutomaticClothingFit59.SourceShapes(def.defName))
                .Concat(asset.BaseModel==null?Enumerable.Empty<string>():BodyVariants53.ClothingShapes).Distinct();
            foreach(string shape in shapes){
                if(!BodyVariants53.StandingBodies(shape,Race).Any(row=>def.apparel.developmentalStageFilter.HasFlag(row.Stage)))continue;
                var active=ForShape(asset,shape);
                var part=active.Fits.GetValueOrDefault(shape)??AutomaticClothingFit59.UnwornSource(def.defName,shape)??active.BaseModel;
                if(part==null)continue;
                var b=part.mesh.bounds;
                yield return new(def.defName,shape,FittingLayer(active,def),zones,
                    new(PanelFitKernel59.ToNumber(b.min),PanelFitKernel59.ToNumber(b.max)),part.Topology.Sum(t=>t.Length/3));
            }
        }
        static FitSelection SelectionFor(OutfitKey key,Part body,bool bindFinal=false){
            var visible=ApparelVisibility59.VisibleIds(key.OrderedDefs.Split('\n'));
            var defs=visible.Select(DefDatabase<ThingDef>.GetNamedSilentFail).ToArray();
            if(defs.Any(d=>d?.apparel==null)||visible.Any(n=>!assets.ContainsKey(n)))return null;
            return new FitSelection(key.Shape,visible,defs,null,body,true,bindFinal);
        }
        public string Signature(FitSlot slot){
            if(slot.Context!="standing")return null;
            if(slot.Outfit.OrderedDefs.Split('\n').Any(n=>DefDatabase<ThingDef>.GetNamedSilentFail(n)==null))return "";
            var selected=SelectionFor(slot.Outfit,BodyVariants53.ReferenceBody(slot.Outfit.Shape));
            var row=selected?.Rows.FirstOrDefault(r=>r.Name==slot.Target&&(slot.Index<0||r.Index==slot.Index));
            if(selected!=null&&TieGroups(selected,slot.Outfit.Shape).Length!=0)return null;
            return row!=null&&selected.Body!=null&&!selected.SelectFromSolvedLower?selected.Receipt(slot.Outfit,row).Signature:"";
        }
        public IClothingWarmPlan59 Plan(OutfitKey key) {
            var all=key.OrderedDefs.Split('\n').Select(DefDatabase<ThingDef>.GetNamedSilentFail).ToArray();
            if(all.Any(def=>def?.apparel==null))return null;
            var bodies=BodyVariants53.StandingBodies(key.Shape,Race)
                .Where(row=>all.All(def=>def.apparel.developmentalStageFilter.HasFlag(row.Stage)))
                .Select(row=>row.Body).Distinct().ToArray();
            if(bodies.Length==0)return null;
            var selection=SelectionFor(key,bodies[0],bindFinal:true);
            if(selection==null)return null;
            var definitions=selection.Rows.Select(row=>DefDatabase<ThingDef>.GetNamedSilentFail(row.Name)).ToArray();
            if(definitions.Length==0)return null;
            return new WarmLayers(key,definitions,bodies);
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

    static FitRow StartingRow(string shape,int index,string style,ThingDef definition){
        var asset=ForShape(assets[style],shape);
        var source=asset.Fits.GetValueOrDefault(shape);
        return new(index,style,asset,null,source,FittingLayer(asset,definition,source));
    }

    sealed class FitSelection {
        public readonly FitRow[] Rows,Ordered;
        public readonly Part Body;
        public readonly Asset BodyAsset;
        public readonly bool SelectFromSolvedLower;
        public FitReceipt Receipt(OutfitKey outfit,FitRow target){
            using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);
            writer.Write(ClothingFitCache59.SolverRevision);
            writer.Write(CacheCompatibility59.ReceiptRuntimeVersion);
            writer.Write(ClothingFitCache59.Fingerprint(Body));
            var supports=new List<double>();
            foreach(var row in Ordered){
                if(row.Index!=target.Index&&row.Layer>=target.Layer)continue;
                bool automatic=row.Automatic(outfit.Shape,supports.Count(layer=>layer<row.Layer));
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
            int occurrence=Rows.Take(target.Index).Count(row=>row.Name==target.Name);
            int canonicalIndex=Array.FindIndex(visible,name=>name==target.Name&&occurrence--==0);
            return new(new(outfit,target.Name,"standing",canonicalIndex),Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream.ToArray())));
        }
        public FitSelection(string shape,string[] styles,ThingDef[] original,bool[] replaced,Part baseBody,bool useWornBodies,bool bindFinal=false){
            Body=baseBody;
            Rows=new FitRow[styles.Length];
            for(int i=0;i<Rows.Length;i++)Rows[i]=StartingRow(shape,i,styles[i],original[i]);
            string InitialSort(FitRow row)=>(row.Part??row.Asset.BaseModel??row.SolverSource(shape)) is {} source?
                ClothingFitCache59.Fingerprint(source):"";
            Ordered=bindFinal?Rows:Rows.OrderBy(row=>row.Layer).ThenBy(InitialSort,StringComparer.Ordinal).ToArray();
            if(useWornBodies&&baseBody?.mesh.name.StartsWith("Body53_")==true){
                var candidates=Ordered.Where(row=>replaced?[row.Index]!=true&&row.Asset.WornBodies.ContainsKey(shape));
                // Equivalent to the stable ordinary ranking without materializing unrelated fits.
                var ranked=candidates.OrderByDescending(row=>row.Layer)
                    .ThenBy(row=>ClothingFitCache59.Fingerprint(row.Asset.WornBodies[shape]),StringComparer.Ordinal);
                BodyAsset=(bindFinal?ranked.ThenBy(InitialSort,StringComparer.Ordinal):ranked).FirstOrDefault()?.Asset;
                Body=BodyAsset?.WornBodies[shape]??baseBody;
            }
            if(bindFinal)return;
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
    // OrderBy is stable in the live path. Only an exact initial sort tie can
    // depend on the worn list's order. Distinct Defs may apply different policies
    // even when they start from the same mesh.
    static int[][] TieGroups(FitSelection selection,string shape){
        string InitialGeometry(FitRow row){
            var initial=row.Asset.Fits.GetValueOrDefault(shape)??row.Asset.BaseModel??AutomaticClothingFit59.UnwornSource(row.Name,shape);
            return initial==null?"":ClothingFitCache59.Fingerprint(initial);
        }
        return selection.Rows.GroupBy(row=>(row.Layer,Geometry:InitialGeometry(row)))
            .Where(group=>group.Select(row=>row.Name).Distinct(StringComparer.Ordinal).Skip(1).Any())
            .Select(group=>group.Select(row=>row.Index).ToArray()).ToArray();
    }
    static bool NextOrder(ThingDef[] defs){
        int Compare(int a,int b)=>string.CompareOrdinal(defs[a].defName,defs[b].defName);
        int last=defs.Length-2;
        while(last>=0&&Compare(last,last+1)>=0)last--;
        if(last<0)return false;
        int next=defs.Length-1;
        while(Compare(last,next)>=0)next--;
        (defs[last],defs[next])=(defs[next],defs[last]);
        Array.Reverse(defs,last+1,defs.Length-1-last);
        return true;
    }
    // Keep the real assembly stack suspended at each asynchronous dependency.
    // Later rows see the exact installed Parts, including earlier contact corrections.
    sealed class WarmLayers(OutfitKey key,ThingDef[] definitions,Part[] bodies):IClothingWarmPlan59 {
        internal OutfitKey Key=>key;
        internal FitSelection Selection {get;private set;}
        internal ThingDef[] Definitions {get;private set;}
        internal FinalHairStyle59 HairStyle {get;private set;}
        internal FitSelection Select(Part body,bool bindFinal)=>new(key.Shape,Definitions.Select(d=>d.defName).ToArray(),Definitions,null,body,true,bindFinal);
        public bool HasVerifiedSheet {get;private set;}
        public bool CanContinueAfterRejection=>true;
        public bool YieldedToMenu {get;private set;}
        public bool HadRejectedAssembly {get;private set;}
        internal void RejectAssembly(){HadRejectedAssembly=true;}
        internal WorkResult Previous {get;private set;}
        IEnumerator<FitInput> assembly;
        Part outer,inner,bodyOutput;
        bool[] mask;
        bool lining;
        public bool HasPendingContact=>finalKey!=null||hairWorker!=null||outer!=null;
        public FitInput Next(WorkResult? previous){
            Previous=previous.GetValueOrDefault();
            assembly??=Run().GetEnumerator();
            if(assembly.MoveNext())return assembly.Current;
            assembly.Dispose();
            return null;
        }
        IEnumerable<FitInput> Run(){
            // The last draw crops and regional contacts walk native row order. Even two different
            // layers can affect one another here. Enumerate each distinct visible sequence lazily.
            foreach(var body in bodies){
                var order=definitions.OrderBy(d=>d.defName,StringComparer.Ordinal).ToArray();
                do{
                    Definitions=order;currentBody=body.mesh.name;
                    bool hairDependent=order.Any(d=>HeadwearRuntime59.NeedsHairForFinal(d.defName));
                    var styles=hairDependent?HeadwearRuntime59.RegisteredFinalHairStyles():
                        Enumerable.Repeat<FinalHairStyle59>(null,1);
                    bool seen=false;
                    foreach(var hair in styles){
                        seen=true;HairStyle=hair;variantVisited=false;
                        Selection=Select(body,bindFinal:true);
                        foreach(var request in Assemble(null,null,null,key.Shape,body,new Outfit(),this))yield return request;
                        if(!variantVisited)HadRejectedAssembly=true;
                        foreach(var step in OwnerFrame())yield return step;
                    }
                    if(!seen){
                        RequireLiveHead();
                        foreach(var step in OwnerFrame())yield return step;
                    }
                }while(NextOrder(order));
            }
        }
        internal IEnumerable<FitInput> OwnerFrame(){
            YieldedToMenu=true;
            yield return null;
            YieldedToMenu=false;
        }
        string finalKey,currentBody;
        FinalGeometry finalOutput;
        public bool AcceptsTransient(WorkResult result)=>result.State==WorkState.MemoryOnly&&
            (finalKey!=null&&finalOutput==null&&result.Install is FinalReadResult ||
             hairWorker!=null&&(result.Install is HairWarmResult {Durable:false,DiskHit:true} or HairPlacementReady));
        public bool AllFinalRecords=>!HadRejectedAssembly&&!RequiresLiveHead&&variantVisited;
        public bool RequiresLiveHead {get;private set;}
        bool variantVisited;
        long finalGeneration;
        internal long FinalDiskEpoch {get;private set;}=-1;
        internal void RequireLiveHead(){RequiresLiveHead=true;variantVisited=true;}
        internal bool DrawReady {get;private set;}
        internal IEnumerable<FitInput> VerifyDrawReady(FinalGeometry graph,string shape,Part body,string outfitAddress){
            DrawReady=!graph.NeedsHeadPlacementOrHair;
            if(graph.NeedsHeadPlacementOrHair){
                var coverage=new HairWarmCoverage();
                foreach(var work in graph.WarmShellHair(this,Selection,shape,body,outfitAddress,coverage))yield return work;
                DrawReady=coverage.Complete;
                if(!DrawReady)RequiresLiveHead=true;
            }
            variantVisited=true;
        }
        internal void StageFinal(string address,FinalGeometry output){finalKey=address;finalOutput=output;}
        internal FinalGeometry FinishFinalRead(){
            if(Previous.Install is not FinalReadResult read)throw new IOException("No final outfit read result");
            finalKey=null;
            finalGeneration=read.Generation;FinalDiskEpoch=read.DiskEpoch;
            if(finalGeneration!=ClothingFitCache59.Store.ContactGeneration)throw new IOException("Outfit cache cleared during verification");
            return read.Geometry;
        }
        internal void FinishFinalWrite(){
            if(Previous.Install is not FinalWriteResult {Durable:true})throw new IOException("No durable final outfit");
            finalKey=null;finalOutput=null;
        }
        string hairAddress;
        Func<CancellationToken,IFitInstallData> hairWorker;
        internal void StageHair(string address,Func<CancellationToken,IFitInstallData> work){
            hairAddress=address;hairWorker=work;
        }
        internal void FinishHairPlacement(){
            if(Previous.Install is not HairPlacementReady ready||ready.Generation!=finalGeneration||
               ClothingFitCache59.Store.ContactGeneration!=finalGeneration)throw new IOException("No current neutral head placement");
            hairAddress=null;hairWorker=null;
        }
        internal bool HairPresent(){
            if(Previous.Install is not HairWarmResult saved||saved.Generation!=finalGeneration||
               ClothingFitCache59.Store.ContactGeneration!=finalGeneration)throw new IOException("Head/hair cache changed during verification");
            hairAddress=null;hairWorker=null;
            return saved.Durable;
        }
        internal void FinishHair(){
            if(!HairPresent())throw new IOException("No current durable head/hair fit");
        }
        internal void StageBody(Part garment,Part skin,bool[] slots,Part fitted){
            outer=garment;inner=skin;mask=slots;bodyOutput=fitted;
        }
        internal void FinishBody(){
            if(Previous.Install is not CapeCollarCoverage59.BodyRecordResult {Durable:true})
                throw new IOException("No durable result for the requested body contact");
            outer=inner=bodyOutput=null;mask=null;
        }
        internal void Stage(Part strap,Part armor,bool[] slots){outer=strap;inner=armor;mask=slots;}
        internal void StageLining(Part source,Part fitted){outer=source;inner=fitted;mask=null;lining=true;}
        public WorkState SubscribeContact(Action<WorkResult> finish,out FitSubscription subscription){
            if(hairWorker!=null){
                return ClothingWarmMenu59.EnqueueWarmContact("outfit-hair/"+hairAddress,
                    ()=>finalGeneration==ClothingFitCache59.Store.ContactGeneration?hairWorker:null,result=>{
                        if(result.Install is HairWarmResult {Durable:true} saved)
                            result=result with {State=saved.DiskHit?WorkState.Disk:WorkState.Solved};
                        finish(result);
                    },out subscription);
            }
            if(finalKey!=null){
                string address=finalKey;var graph=finalOutput;
                var ordered=Definitions.Select(d=>d.defName).ToArray();
                string broad=OutfitHint(null,null,ordered),exact=OutfitHint(key.Shape,currentBody,ordered,HairStyle?.Id);
                return ClothingWarmMenu59.EnqueueWarmContact((graph==null?"outfit-probe/":"outfit-write/")+address,
                    ()=>{
                        if(graph!=null&&finalGeneration!=ClothingFitCache59.Store.ContactGeneration)return null;
                        return PrepareMenuFinal(address,graph,broad,exact,FinalDiskEpoch);
                    },result=>{
                        if(result.Install is FinalReadResult {Geometry:not null} || result.Install is FinalWriteResult {Durable:true,DiskHit:true})
                            result=result with {State=WorkState.Disk};
                        else if(result.Install is FinalWriteResult {Durable:true})result=result with {State=WorkState.Solved};
                        finish(result);
                    },out subscription);
            }
            var placed=outer;var support=inner;var flexible=mask;var bodyFit=bodyOutput;
            var disk=ClothingFitCache59.Store;
            bool settle=lining;
            var identity=StrapPreparation.InMemoryContactKey(placed,support,flexible);
            return ClothingWarmMenu59.EnqueueWarmContact((bodyFit!=null?"body/":settle?"lining/":"")+identity,()=>{
                if(bodyFit!=null)return CapeCollarCoverage59.PrepareBodyRecord(placed,support,flexible,bodyFit,disk,key);
                if(settle)return CapeCollarCoverage59.PrepareStrapLining(placed,support,disk,key);
                var snapshot=CapeCollarCoverage59.CaptureStrapInput(placed,support,flexible);
                return token=>CapeCollarCoverage59.ResolveStrap(snapshot,disk,token,key);
            },result=>{
                if(result.Install is CapeCollarCoverage59.StrapSolution {Durable:true} ready)
                    result=result with {State=ready.DiskHit?WorkState.Disk:WorkState.Solved};
                if(result.Install is CapeCollarCoverage59.LiningResult {Durable:true} sheet)
                    result=result with {State=sheet.DiskHit?WorkState.Disk:WorkState.Solved};
                if(result.Install is CapeCollarCoverage59.BodyRecordResult {Durable:true} body)
                    result=result with {State=body.DiskHit?WorkState.Disk:WorkState.Solved};
                finish(result);
            },out subscription);
        }
        internal Part InstallContact(){
            var installed=Previous.Install switch {
                CapeCollarCoverage59.LiningResult {Durable:true} result when lining=>result.Install(outer,inner),
                CapeCollarCoverage59.StrapSolution {Durable:true} result when !lining=>CapeCollarCoverage59.InstallStrap(outer,inner,mask,result),
                _=>throw new IOException("No durable result for the requested contact")
            };
            outer=inner=null;mask=null;lining=false;
            return installed;
        }
        internal void VerifySheet(string def,AutomaticClothingFit59.Result fit,Part source,FitReceipt receipt){
            if(!AutomaticClothingFit59.IsDiskSheet(def))return;
            var store=ClothingFitCache59.Store;
            long epoch=store.Epoch;
            if(store.ReadSheet(fit.CacheKey,epoch,receipt?.Slot,source.basis.Length)!=null){HasVerifiedSheet=true;return;}
            ClothingFitCache59.WriteSheet(fit,source,epoch,receipt);
            if(store.ReadSheet(fit.CacheKey,epoch,receipt?.Slot,source.basis.Length)==null)
                throw new IOException("The fitted sheet has no complete disk record");
            HasVerifiedSheet=true;
        }
    }
}
static partial class AutomaticClothingFit59 {
    internal static bool IsDiskSheet(string def)=>profiles[def].mode=="drape";
    internal static bool HasRigidPanelProfile(string def,string shape)=>labels.ContainsKey((def,shape));
    internal static int[] PanelGroups(string def,string shape,Part part)=>
        sources.TryGetValue((def,shape),out var source)&&SamePanelLayout(part,source)
        ?labels.GetValueOrDefault((def,shape)):null;
    internal static IEnumerable<string> SourceShapes(string def)=>sources.Keys.Where(k=>k.Item1==def).Select(k=>k.Item2);
}
