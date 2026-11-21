using Microsoft.Xna.Framework;
using P = Luxcinder.Content.NPCs.Bosses.AquariusMirus.AquariusPuzzleRules;

int checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
Check(Enumerable.Range(0,8).Select(i=>P.NextAttack(i,false,false)).SequenceEqual(new[]{1,0,1,2,1,0,1,2}),"first phase teaches guiding before alternating safe zones and movement");
Check(Enumerable.Range(0,6).Select(i=>P.NextAttack(i,true,true)).SequenceEqual(new[]{3,1,0,1,2,1}),"second phase explicitly places guiding after the trident seal");
Check(Enumerable.Range(0,30).All(i=>P.NextAttack(i,true,false)!=3),"a dead companion never leaves an empty attack slot");
Check(P.FailureDamage(100)==15&&P.FailureDamage(200)==30&&P.FailureDamage(500)==60&&P.FailureDamage(int.MaxValue)==60,"failure penalty scales with the player and has a hard upper cap");
foreach(int maximum in new[]{201,2800,3640,int.MaxValue})
{
    int life=maximum;
    for(int i=0;i<20;i++)life-=P.MechanismDamage(life,maximum,0,10);
    Check(life==P.GateLife(maximum,0)&&(long)life*100<=(long)maximum*60,"mechanisms stop exactly on a reachable sixty-percent gate: "+maximum);
    Check(P.MechanismDamage(life,maximum,0,10)==0,"a solved mechanism cannot bypass the mandatory seal: "+maximum);
    life=(int)((long)maximum*4/10);
    for(int i=0;i<20;i++)life-=P.MechanismDamage(life,maximum,1,15);
    Check(life==P.GateLife(maximum,1)&&(long)life*100<=(long)maximum*10,"second phase reaches but cannot skip the final seal: "+maximum);
}
Check(P.SegmentHits(new Vector2(-100,0),new Vector2(100,0),new Vector2(0,40),46),"receiver accepts generous visible halo hits");
Check(!P.SegmentHits(new Vector2(-100,0),new Vector2(-50,0),Vector2.Zero,46),"receiver beyond the moving ray head cannot activate early");
Check(P.MechanismDamage(500,2800,1,15)==220,"primed reward respects the final gate instead of overkilling it");
Console.WriteLine($"{checks} puzzle rules checks passed.");
