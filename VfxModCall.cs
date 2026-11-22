using Luxcinder.Common.Graphics.Vfx;

namespace Luxcinder;

public partial class Luxcinder
{
    public override object Call(params object[] args)
    {
        if (VfxExternalApi.Accepts(args)) return VfxExternalApi.Call(args);
#if !LUXCINDER_PRODUCTION
        return CallDevelopment(args??System.Array.Empty<object>());
#else
        return base.Call(args??System.Array.Empty<object>());
#endif
    }
}
