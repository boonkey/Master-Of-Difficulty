using Bindito.Core;

namespace MoDSwapTest;

[Context("MainMenu")]
internal class SwapTestConfigurator : Configurator
{
    protected override void Configure()
    {
        Bind<SwapTestPanel>().AsSingleton();
    }
}
