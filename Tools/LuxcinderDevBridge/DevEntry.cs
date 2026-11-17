#if LUXCINDER_DEV
namespace Luxcinder;

public partial class Luxcinder
{
    public override object Call(params object[] args) => DevelopmentBridge.DevEndpoint.Handle(this, args);
}
#endif
