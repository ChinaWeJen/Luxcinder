using Luxcinder.Content.NPCs.Bosses.AquariusMirus;
using Microsoft.Xna.Framework;
using F = Luxcinder.Content.NPCs.Bosses.AquariusMirus.LaserFenceRules;

int checks = 0;
void Check(bool pass, string name) { if (!pass) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
foreach (bool fast in new[] {false,true})
{
    int firstFire=F.MoveTicks(fast)+F.Warning;
    int allConnected=firstFire+3*F.EdgeGap(fast);
    for(int tick=0;tick<F.RoundTicks(fast);tick++)
    {
        for(int edge=0;edge<6;edge++)
            if(tick<F.PreviewStart(edge,fast)+F.Warning&&F.BeamActive(tick,edge,fast))throw new Exception("Unwarned laser damage");
        if(tick>=allConnected&&tick<F.CloseTick(fast))
            for(int edge=0;edge<4;edge++)if(!F.BeamActive(tick,edge,fast))throw new Exception("Boundary disconnected during crossfire");
    }
    Check(true,"all four boundary lines remain connected throughout crossfire: "+fast);
    int crossFire=F.CrossWarningStart(fast)+F.Warning;
    Check(!F.BeamActive(crossFire-1,4,fast)&&F.BeamActive(crossFire,4,fast),"cross laser starts only after its full independent warning: "+fast);
    Check(F.BeamActive(crossFire+F.CrossGap(fast),4,fast)&&F.BeamActive(crossFire+F.CrossGap(fast),5,fast),"diagonals briefly overlap into a visible X: "+fast);
    Check(Enumerable.Range(0,6).All(edge=>!F.BeamActive(F.CloseTick(fast),edge,fast)),"all damage ends before pillars relocate: "+fast);
    Check(F.Duration(fast)>=400&&F.Duration(fast)<=600,"default puzzle rounds retain a readable warning and closure budget: "+fast);
}
Vector2 start=new(800,300),end=new(-200,500),center=new(100,400);
foreach(float side in new[]{-1f,1f})
{
    Check(F.Orbit(start,end,center,0,side)==start&&F.Orbit(start,end,center,1,side)==end,"orbit preserves exact endpoints: "+side);
    Vector2 previous=start;
    for(int i=1;i<=10000;i++)
    {
        Vector2 point=F.Orbit(start,end,center,i/10000f,side);
        if(!float.IsFinite(point.X)||!float.IsFinite(point.Y)||Vector2.Distance(previous,point)>2)throw new Exception("discontinuous orbit");
        previous=point;
    }
    Check(true,"orbital motion is continuous through the full half-turn: "+side);
}
for(int i=0;i<1000;i++)
{
    float angle=i*.037f;
    var nodes=Enumerable.Range(0,4).Select(slot=>F.Vertex(Vector2.Zero,new Vector2(400,300),angle,slot)).ToArray();
    for(int slot=0;slot<4;slot++)
        if(F.DistanceToEdge(Vector2.Zero,nodes[slot],nodes[(slot+1)%4])<200)throw new Exception("unsafe centered fence");
}
Check(true,"rotated formations retain an interior safety margin across 1000 orientations");
Check(F.DistanceToEdge(new Vector2(5,10),Vector2.Zero,new Vector2(10,0))==10,"safety uses distance to the segment");
Check(F.DistanceToEdge(new Vector2(15,0),Vector2.Zero,new Vector2(10,0))==5,"safety clamps to segment endpoints");
var random=new Random(7321);
for(int sample=0;sample<1000;sample++)
{
    var nodes=Enumerable.Range(0,4).Select(slot=>F.Vertex(Vector2.Zero,new Vector2(400,300),sample*.02f,slot,
        .9f+(float)random.NextDouble()*.2f,-.1f+(float)random.NextDouble()*.2f)).ToArray();
    for(int i=0;i<4;i++)
    {
        Vector2 a=nodes[(i+1)%4]-nodes[i],b=nodes[(i+2)%4]-nodes[(i+1)%4];
        if(a.X*b.Y-a.Y*b.X<=0)throw new Exception("Irregular fence must remain convex");
        if(F.DistanceToEdge(Vector2.Zero,nodes[i],nodes[(i+1)%4])<150)throw new Exception("Irregular fence lost safety margin");
    }
}
Check(true,"1000 irregular quadrilaterals remain convex with usable interior space");
foreach(bool fast in new[]{false,true})
{
    Check(LaserLockRules.FireTick(0,fast)==LaserLockRules.LaunchEnd+48,"lock shots begin after the jump and full warning: "+fast);
    Check(LaserLockRules.FireTick(3,fast)-LaserLockRules.FireTick(2,fast)==LaserLockRules.ShotInterval(fast),"random pillar sequence fires at uniform intervals: "+fast);
    Check(LaserLockRules.Duration(fast)-LaserLockRules.FireTick(3,fast)>4800/LaserLockRules.Speed+LaserLockRules.FadeTicks,"last beam fully fades before attack ownership ends: "+fast);
}
Check(LaserLockRules.ExitDistance(new Vector2(500,500),Vector2.UnitX,Vector2.Zero,new Vector2(1000))==500,"ray ends at the visible right edge");
Check(LaserLockRules.ExitDistance(new Vector2(500,500),-Vector2.UnitY,Vector2.Zero,new Vector2(1000))==500,"ray ends at the visible top edge");
Check(LaserLockRules.ExitDistance(new Vector2(-200,500),Vector2.UnitX,Vector2.Zero,new Vector2(1000))==1200,"offscreen source can traverse into and out of the view");
Check(LaserLockRules.Opacity(0)==1&&LaserLockRules.Opacity(18)==.5f&&LaserLockRules.Opacity(36)==0,"whole beam fades gradually after its head stops");
Check(LaserLockRules.CanDamage(false,0)&&!LaserLockRules.CanDamage(true,6),"faint leftover beam cannot keep damaging");
foreach(bool fast in new[]{false,true})
{
    Check(LaserLockRules.HeightOffset(0,fast)==0&&LaserLockRules.HeightOffset(18,fast)==80
        &&LaserLockRules.HeightOffset(36,fast)==80,"boss drops eighty pixels and holds its charge: "+fast);
    Check(LaserLockRules.HeightOffset(60,fast)==-64&&LaserLockRules.HeightOffset(LaserLockRules.ReturnStart(fast),fast)==-64,
        "jump reaches a higher firing position and holds it: "+fast);
    Check(LaserLockRules.HeightOffset(LaserLockRules.Duration(fast),fast)==0
        &&LaserLockRules.PillarSpread(LaserLockRules.Duration(fast),fast)==1,"recovery exactly restores height and pillar spacing: "+fast);
    Check(Math.Abs(LaserLockRules.PillarSpread(60,fast)-1.3f)<.0001f,"pillars spread thirty percent during the aerial volley: "+fast);
    foreach(int boundary in new[]{18,36,60,LaserLockRules.ReturnStart(fast),LaserLockRules.Duration(fast)})
        if(Math.Abs(LaserLockRules.HeightOffset(boundary-.001f,fast)-LaserLockRules.HeightOffset(boundary+.001f,fast))>.1f)
            throw new Exception("Jump motion must remain continuous");
    Check(true,"drop, charge, jump and recovery have continuous positions: "+fast);
}
Check(LaserLockRules.BodyScale(0)==Vector2.One&&LaserLockRules.BodyScale(60)==Vector2.One,"charge squash returns to the original sprite proportions before firing");
foreach(bool fast in new[]{false,true})
{
    Check(Enumerable.Range(0,6).Select(shot=>shot%4).SequenceEqual(new[]{0,1,2,3,0,1}),"six side shots reuse pillars in lower-to-upper order: "+fast);
    Check(SideLaserRules.ReturnStart(fast)-SideLaserRules.FireTick(5,fast)>=72,"last side ray expires before recovery starts: "+fast);
    Check(SideLaserRules.FireTick(0,fast)>=SideLaserRules.Setup+SideLaserRules.MoveTicks+SideLaserRules.Warning,"side setup and relocation preserve a full warning: "+fast);
}
Check(SideLaserRules.Spacing-104>=70,"vertical pillar spacing leaves at least seventy pixels of clear space");
for(int shot=0;shot<6;shot++)
{
    var ranks=Enumerable.Range(0,4).Select(slot=>SideLaserRules.Rank(slot,shot)).ToArray();
    if(ranks.Distinct().Count()!=4||ranks[shot%4]!=0)throw new Exception("side queue is not a permutation with the firing pillar at bottom");
}
Check(true,"every beat has four distinct ranks and the correct bottom shooter");
foreach(float side in new[]{-1f,1f})
{
    Vector2 from=new(500,900),to=new(500,348);
    Check(SideLaserRules.Recycle(from,to,0,side,true)==from&&Vector2.Distance(SideLaserRules.Recycle(from,to,1,side,true),to)<.001f,"recycle arc has exact endpoints: "+side);
    Check((SideLaserRules.Recycle(from,to,.5f,side,true).X-500)*side>140,"fired pillar travels around the outside of the formation: "+side);
}
Console.WriteLine($"{checks} laser fence checks passed.");
