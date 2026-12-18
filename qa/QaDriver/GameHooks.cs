using System.IO;
using Bindito.Core;
using Timberborn.GameSaveRuntimeSystem;
using Timberborn.Options;
using Timberborn.SingletonSystem;
using Timberborn.TickSystem;

namespace MoDQaDriver;

/// Gives the driver the two game services that have no on-screen control.
public class GameHooks : ILoadableSingleton, IUnloadableSingleton
{
    public static GameHooks? Current { get; private set; }

    private readonly GameSaver _saver;
    private readonly Ticker _ticker;
    public IOptionsBox OptionsBox { get; }

    public GameHooks(GameSaver saver, Ticker ticker, IOptionsBox optionsBox)
    {
        _saver = saver;
        _ticker = ticker;
        OptionsBox = optionsBox;
    }

    /// Same order as the game's own save: parts of the world can only be read between ticks.
    public void Save(Stream stream)
    {
        _ticker.FinishFullTick();
        _saver.SaveWithoutFinishingTick(stream);
    }

    public void Load() => Current = this;

    public void Unload() => Current = null;
}

[Context("Game")]
internal class GameHooksConfigurator : Configurator
{
    protected override void Configure() => Bind<GameHooks>().AsSingleton();
}
