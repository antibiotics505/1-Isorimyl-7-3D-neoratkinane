using UnityEngine;
namespace RatkinFacePlaybackTest;

sealed partial class VeilContact59 {
 // The solver's static rest geometry depends on the outfit, while pitch, clock, velocity,
 // skinned vertices and live animation belong to each wearer.
 internal sealed class RestRecord {
  readonly int standing,neutral,vertices;
  readonly int[] moving;
  readonly float[] weights,freeHem,tuck,tops;
  readonly float[][] gaps;
  readonly GarmentEnvelope59[] supports;

  RestRecord(int standing,int neutral,int count,int[] moving,float[] weights,float[] freeHem,float[] tuck,
     float[] tops,float[][] gaps,GarmentEnvelope59[] supports){
   this.standing=standing;this.neutral=neutral;vertices=count;this.moving=moving;
   this.weights=weights;this.freeHem=freeHem;this.tuck=tuck;this.tops=tops;this.gaps=gaps;this.supports=supports;
  }

  internal static RestRecord Freeze(VeilContact59 fit,Func<Part,int> index){
   try{return new(index(fit.basis),index(fit.neutral),fit.basis.basis.Length,fit.moving,fit.weights,
      fit.freeHem,fit.tuck,fit.supportTops,fit.restGaps,fit.supports);}
   finally{if(!ReferenceEquals(fit.basis,fit.neutral))UnityEngine.Object.Destroy(fit.neutral.mesh);}
  }

  internal void Write(BinaryWriter w){
   w.Write(standing);w.Write(neutral);w.Write(vertices);FinalFitWire.Array(w,moving);
   FinalFitWire.Array(w,weights);FinalFitWire.Array(w,freeHem);FinalFitWire.Array(w,tuck);FinalFitWire.Array(w,tops);
   for(int i=0;i<supports.Length;i++){supports[i].WriteFinal(w);FinalFitWire.Array(w,gaps[i]);}
  }

  internal static RestRecord Read(BinaryReader r,int nodes){
   int standing=r.ReadInt32(),neutral=r.ReadInt32(),vertices=r.ReadInt32();
   if((uint)standing>=(uint)nodes||(uint)neutral>=(uint)nodes||vertices<1)throw new InvalidDataException("Veil part binding");
   var moving=FinalFitWire.Array<int>(r);int previous=-1;
   foreach(int vertex in moving){
    if(vertex<=previous||(uint)vertex>=(uint)vertices)throw new InvalidDataException("Veil moving vertex");
    previous=vertex;
   }
   var weights=FinalFitWire.Floats(r,moving.Length);var hem=FinalFitWire.Floats(r,moving.Length);
   var tuck=FinalFitWire.Floats(r,moving.Length);var tops=FinalFitWire.Floats(r,-1);
   var envelopes=new GarmentEnvelope59[tops.Length];var gaps=new float[tops.Length][];
   for(int i=0;i<envelopes.Length;i++){
    envelopes[i]=GarmentEnvelope59.ReadFinal(r);
    gaps[i]=FinalFitWire.Array<float>(r,moving.Length);
    if(gaps[i].Any(x=>float.IsNaN(x)||float.IsNegativeInfinity(x)))throw new InvalidDataException("Veil rest clearance");
   }
   return new(standing,neutral,vertices,moving,weights,hem,tuck,tops,gaps,envelopes);
  }

  internal bool Bindable(Func<int,int> vertexCount)=>vertexCount(standing)==vertices&&vertexCount(neutral)==vertices;

  internal Motion Restore(Func<int,Part> get){
   var fitted=new VeilContact59(get(standing),get(neutral),moving,weights,freeHem,tuck,tops,gaps,supports);
   return new Motion(fitted);
  }
 }

 VeilContact59(Part basis,Part neutral,int[] moving,float[] weights,float[] freeHem,float[] tuck,
    float[] tops,float[][] gaps,GarmentEnvelope59[] supports){
  this.basis=basis;this.neutral=neutral;this.moving=moving;this.weights=weights;this.freeHem=freeHem;
  this.tuck=tuck;supportTops=tops;restGaps=gaps;this.supports=supports;
 }
}
