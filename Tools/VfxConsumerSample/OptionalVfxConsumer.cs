using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace VfxConsumerSample;

/// <summary>Pass mod.Call from an optional ModLoader.TryGetMod lookup; call only on receiving clients.</summary>
public static class OptionalVfxConsumer
{
    public static IDictionary<string,object> Request(Func<object[],object> call,string operation,params object[] values)
    {
        object[] args=new object[values.Length+3]; args[0]="LuxVfx"; args[1]=1; args[2]=operation;
        values.CopyTo(args,3);
        return call(args) as IDictionary<string,object> ?? throw new InvalidOperationException("Unexpected VFX reply.");
    }
    public static long StartCharge(Func<object[],object> call,Vector2 position)
    {
        var reply=Request(call,"Start","charge",position,new Dictionary<string,object> {
            ["primary"]=Color.Cyan,["animation"]=new Dictionary<string,object> {
                ["loopTicks"]=60,["intensity"]=new Dictionary<string,object> {
                    ["ease"]="Smooth",["keys"]=new float[]{0,0.5f,0.5f,1,1,0.5f} } } });
        return (bool)reply["ok"]?(long)reply["value"]:0;
    }
}
