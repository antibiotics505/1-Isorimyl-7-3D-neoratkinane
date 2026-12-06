using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Reflection;
using Verse;
using RimWorld;
using Waylith.Rendering;
using SharedFigureRuntime.Contracts;

namespace RatkinFacePlaybackTest {
    internal enum PortraitLook { MatchedWorker, ChestnutWorker, Academic }
    internal sealed class PreviewPawnOwner : IDisposable {
        BookBlink blink;
        internal void SampleIdle(int localTick)=>blink.Sample(localTick);
        internal Pawn Subject { get; private set; }

        internal static PreviewPawnOwner FromInstalledProfile(PortraitLook look=PortraitLook.ChestnutWorker,int blinkSeed=471) {
            var kind = DefDatabase<PawnKindDef>.GetNamed("RatkinMerchant");
            if (kind.race != DefDatabase<ThingDef>.GetNamed("Ratkin"))
                throw new InvalidOperationException("Preview kind and race disagree");
            var (hair,colour,uniform)=look switch {
                PortraitLook.MatchedWorker=>("RK_BraidedB",DefaultHairColour(kind),"RK_WorkerWear"),
                PortraitLook.ChestnutWorker=>("RK_Middle2",new UnityEngine.Color(.55f,.30f,.235f,1),"RK_WorkerWear"),
                PortraitLook.Academic=>("RK_middl",new UnityEngine.Color(.585f,.475f,.375f,1),"RK_KO_AcademicUniform"),
                _=>throw new ArgumentOutOfRangeException(nameof(look))
            };
            return new PreviewPawnOwner(kind, DefDatabase<BodyTypeDef>.GetNamed("Thin"),
                DefDatabase<HeadTypeDef>.GetNamed("RK_HeadType_Head1"),
                DefDatabase<HairDef>.GetNamed(hair),colour,DefDatabase<ThingDef>.GetNamed(uniform),blinkSeed);
        }

        static UnityEngine.Color DefaultHairColour(PawnKindDef kind) {
            var race = (AlienRace.ThingDef_AlienRace)kind.race;
            var channel = race.alienRace.generalSettings.alienPartGenerator.colorChannels.Single(c => c.name == "hair");
            using (new RandBlock()) {
                var category = channel.entries.RandomElementByWeight(c => c.weight);
                if (category.first is not ColorGenerator_Options palette)
                    throw new InvalidOperationException("Unsupported Ratkin preview hair palette");
                return palette.NewRandomizedColor();
            }
        }

        sealed class BookApparelOwner(Pawn_ApparelTracker tracker):ThingOwner<Apparel>(tracker) {
            // Local container still maintains real holdingOwner and WornApparel.
            protected override void NotifyAdded(Thing item){}
            protected override void NotifyRemoved(Thing item){}
        }
        static void Equip(Pawn p,ThingDef def) {
            if(p.Spawned||def.thingClass!=typeof(Apparel)||p.apparel.WornApparel.Count!=0)
                throw new InvalidOperationException("Incompatible private uniform");
            var garment=new Apparel{def=def,stackCount=1};
            garment.SetStuffDirect(ThingDefOf.Cloth);
            var holder=new BookApparelOwner(p.apparel);
            var field=typeof(Pawn_ApparelTracker).GetField("wornApparel",BindingFlags.NonPublic|BindingFlags.Instance);
            if(field?.FieldType!=typeof(ThingOwner<Apparel>))throw new MissingFieldException("Pawn_ApparelTracker.wornApparel");
            field.SetValue(p.apparel,holder);
            if(!holder.TryAdd(garment,false)||garment.Wearer!=p)throw new InvalidOperationException("Private uniform ownership");
        }
        static readonly MethodInfo CloneAnimationFrame = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static object PrivateOpeningFrame(object authored, object lidController) {
            if (authored == null) throw new ArgumentNullException(nameof(authored));
            if (lidController == null) throw new InvalidOperationException("Missing preview pawn eyelid controller");
            var copy = CloneAnimationFrame.Invoke(authored, null);
            var lid = authored.GetType().GetField("lidShapeDef") ?? throw new MissingFieldException("AnimationFrame.lidShapeDef");
            if (lid.GetValue(copy) != null) return copy;
            var current = HarmonyLib.AccessTools.Field(lidController.GetType(), "Shape")?.GetValue(lidController);
            if (!lid.FieldType.IsInstanceOfType(current))
                throw new InvalidOperationException("Preview pawn eyelid controller has no valid current shape");
            lid.SetValue(copy, current);
            return copy;
        }

        static void SetPrivateAdulthood(Pawn subject){
            // This unspawned pawn has no game clock at the main menu. The native
            // setter runs growth and lifecycle work, so initialize just its age cache.
            const int adultYears=30;
            int stage=subject.RaceProps.lifeStageAges.FindLastIndex(age=>
                age.minAge<=adultYears&&age.def.defName=="HumanlikeAdult");
            if(subject.Spawned||stage<0)throw new InvalidOperationException("No private adult Ratkin life stage");
            var age=HarmonyLib.AccessTools.Field(typeof(Pawn_AgeTracker),"ageBiologicalTicksInt");
            var lifeStage=HarmonyLib.AccessTools.Field(typeof(Pawn_AgeTracker),"cachedLifeStageIndex");
            if(age?.FieldType!=typeof(long)||lifeStage?.FieldType!=typeof(int))
                throw new InvalidOperationException("Private portrait age cache no longer matches RimWorld");
            age.SetValue(subject.ageTracker,adultYears*(long)RimWorld.GenDate.TicksPerYear);
            lifeStage.SetValue(subject.ageTracker,stage);
        }

        internal PreviewPawnOwner(PawnKindDef kind, BodyTypeDef body, HeadTypeDef head, HairDef hair, UnityEngine.Color hairColour,ThingDef uniform,int blinkSeed) {
            if (kind?.race?.thingClass != typeof(Pawn) || body == null || head == null || hair == null)
                throw new ArgumentException("Incomplete or unsupported preview profile");
            var p = new Pawn { def = kind.race, kindDef = kind, gender = Gender.Female };
            p.ageTracker = new Pawn_AgeTracker(p);
            SetPrivateAdulthood(p);
            p.story = new Pawn_StoryTracker(p) { bodyType = body, headType = head, hairDef = hair };
            p.story.HairColor = hairColour;
            p.style = new Pawn_StyleTracker(p);
            p.apparel = new Pawn_ApparelTracker(p);
            p.health = new Pawn_HealthTracker(p);
            // Other mods can attach arbitrary behavior to initialization.
            foreach (var entry in p.def.comps) {
                var init = entry.compClass.GetMethod(nameof(ThingComp.Initialize),new[]{typeof(CompProperties)});
                if (init?.DeclaringType != typeof(ThingComp))
                    throw new InvalidOperationException("Unreviewed preview component initializer: "+entry.compClass.FullName);
            }
            using (new RandBlock()) p.InitializeComps();
            if (p.AllComps.Count != p.def.comps.Count)
                throw new InvalidOperationException("Incomplete preview pawn components");
            p.story.skinColorOverride=SkinPalette.Colour(SkinPalette.V1[0]);
            // Consume the neutral opening frame from the installed animation definition.
            using (new RandBlock()) {
                FaceSource47.InitBookControllers(p);
                var animation=Type.GetType("FacialAnimation.FaceAnimationDef, FacialAnimation",true);
                var blink=GenDefDatabase.GetDef(animation,"Ratkin_ex_blink",true);
                if(!Equals(animation.GetField("raceName").GetValue(blink),kind.race.defName))
                    throw new InvalidOperationException("Wrong preview animation race");
                this.blink=BookBlink.Bind(p,blink,animation,blinkSeed);
                this.blink.Sample(0);
            }
            Equip(p,uniform);Subject = p;
        }

        internal readonly struct RandBlock : IDisposable {
            public RandBlock() { Rand.PushState(471); }
            public void Dispose() { Rand.PopState(); }
        }
        public void Dispose() { Subject = null; }
    }
}

namespace SettingsPresentation {
    internal sealed class PawnCommandCapture {
        readonly PreviewCaptureV1 session = new();

        internal bool TryDraw(Pawn actor,Func<Pawn,bool> draw,
            Func<IReadOnlyList<MeshDrawCommand>,DrawPropertyArena,bool> submit) =>
            session.TryDraw(actor,draw,submit);
    }
}
