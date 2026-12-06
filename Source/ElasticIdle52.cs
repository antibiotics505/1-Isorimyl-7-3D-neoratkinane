global using SharedIdleMotion = SharedFigureRuntime.Contracts.IdleMotionV1;

namespace RatkinFacePlaybackTest;

// The map and live preview each own their actor's idle state. Both evaluate the Stereoisomer signal.
public sealed class ElasticIdle52 {
 public float Amount{get;private set;} public float Secondary{get;private set;}
 public int Pulses{get;private set;}
 public float Start{get;private set;}=-1; public float Duration{get;private set;}
 public float Scale{get;private set;} public float Next{get;private set;}
 public bool Quiet{get;private set;}
 readonly SharedIdleMotion state=new();

 public void Reset(){
  state.Reset();
  Start=-1;Amount=Secondary=0;Quiet=false;
 }

 internal void SamplePrecise(double now,bool eligible,bool quiet,int seed){
  (Amount,Secondary,Pulses,Start,Duration,Scale,Next,Quiet)=state.SamplePrecise(now,eligible,quiet,seed);
 }

 internal void SampleTicks(double tick,bool eligible,bool quiet,int seed){
  (Amount,Secondary,Pulses,Start,Duration,Scale,Next,Quiet)=state.SampleTicks(tick,eligible,quiet,seed);
 }

 public void Sample(float now,bool eligible,bool quiet,int seed){
  (Amount,Secondary,Pulses,Start,Duration,Scale,Next,Quiet)=state.Sample(now,eligible,quiet,seed);
 }
}
