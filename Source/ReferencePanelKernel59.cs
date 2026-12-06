using System.Collections.Immutable;
using System.Text.Json;
using RatkinFacePlaybackTest.ClothingCache;
using V=UnityEngine.Vector3;
using N=System.Numerics.Vector3;

namespace RatkinFacePlaybackTest;

internal sealed partial class PanelFitKernel59 : IFitKernel {
    internal const string Revision="clothing59/rigid-panels/fixed-topology-1";
    public string CacheContract=>Revision;
    internal sealed record Policy(string Target,string Variant,bool Covered,float MaxMove,int[] Labels,
        RigidClothingFit59.PanelRule[] Rules,RigidClothingFit59.JointRule Joint);
    internal static V ToGame(N x)=>new(x.X,x.Y,x.Z);
    internal static N ToNumber(V x)=>new(x.x,x.y,x.z);
    public FitOutput Solve(FitInput input,CancellationToken token) {
        if(input.Solver!=Revision)throw new InvalidDataException("Wrong solver revision");
        var policy=JsonSerializer.Deserialize<Policy>(input.Decisions)??throw new InvalidDataException("Missing panel constraints");
        var source=input.Source;
        if(policy.Labels.Length!=source.Positions.Length||policy.Rules.Length==0)
            throw new InvalidDataException("Panel constraints do not match the selected source");
        var geometry=input.Lower.Prepend(input.Body);
        var contacts=geometry.Select(part=>
            ((object)part,(Func<(V[],int[])>)(()=>(part.Positions.Select(ToGame).ToArray(),part.Indices.ToArray()))));
        var positions=source.Positions.Select(ToGame).ToArray();
        var fit=RigidClothingFit59.FitSnapshot(positions,source.Normals.Select(ToGame).ToArray(),source.Indices.ToArray(),
            policy.Labels,contacts,policy.Rules,policy.Joint,token);
        if(!fit.pass||!float.IsFinite(policy.MaxMove)||policy.MaxMove<=0)
            return new(false,[],[]);
        for(int i=0;i<positions.Length;i++) {
            if((i&127)==0)token.ThrowIfCancellationRequested();
            if((positions[i]-fit.positions[i]).magnitude>policy.MaxMove)return new(false,[],[]);
        }
        return new(true,fit.positions.Select(ToNumber).ToImmutableArray(),fit.normals.Select(ToNumber).ToImmutableArray());
    }
}
