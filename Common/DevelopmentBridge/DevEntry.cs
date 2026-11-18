#if !LUXCINDER_PRODUCTION
namespace Luxcinder;

public partial class Luxcinder
{
    private object CallDevelopment(object[] args) => DevelopmentBridge.DevEndpoint.Handle(this, args);
}
#endif
