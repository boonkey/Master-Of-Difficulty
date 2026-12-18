using Bindito.Core;

namespace MasterOfDifficulty;

[Context("MainMenu")]
internal class MainMenuConfigurator : Configurator
{
    protected override void Configure()
    {
        Bind<DifficultyPanel>().AsSingleton();
    }
}
