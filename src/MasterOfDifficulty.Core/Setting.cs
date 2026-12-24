using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MasterOfDifficulty.Core;

public enum InputGroup { Weather, Population, Resources, Other }

public enum HazardSwitch { None, Drought, Badtide }

// Everything Core knows about one of the 19 settings. See GameModeSettings for the list.
public abstract class Setting
{
    protected Setting(string name)
    {
        Name = name;
        LabelKey = Texts.Prefix + "Setting." + name;
    }

    // The GameModeSpec property and the name in our JSON, e.g. "DroughtDuration".
    public string Name { get; }
    public InputGroup Group { get; init; }
    // 0 or 1.
    public int Column { get; init; }
    public HazardSwitch Switch { get; init; }
    // In display units: whole percents for a percent setting.
    public Range<int> Limits { get; init; }
    // Full key of the label: ours unless the game has its own word.
    public string LabelKey { get; init; }
    public bool HasTip { get; init; }
    public string? TipKey => HasTip ? Texts.Prefix + "SettingTip." + Name : null;

    // One number box, or a min and a max box for a range.
    public abstract IEnumerable<InputDef> Inputs { get; }

    // The same values with this one pulled into its limits.
    internal abstract GameModeValues Clamp(GameModeValues values);

    internal abstract void Write(JsonWriter writer, GameModeValues values);

    // The same values with this one as the spec has it.
    internal abstract GameModeValues Read(SpecReader reader, JObject spec, GameModeValues values);
}

internal sealed class Setting<T> : Setting
{
    private readonly IValueKind<T> _kind;
    private readonly Func<GameModeValues, T> _get;
    private readonly Func<GameModeValues, T, GameModeValues> _with;

    public Setting(string name, IValueKind<T> kind, Func<GameModeValues, T> get, Func<GameModeValues, T, GameModeValues> with)
        : base(name)
    {
        _kind = kind;
        _get = get;
        _with = with;
    }

    public override IEnumerable<InputDef> Inputs => _kind.Inputs(this, "", _get, _with);

    internal override GameModeValues Clamp(GameModeValues values) => _with(values, _kind.Clamp(_get(values), Limits));

    internal override void Write(JsonWriter writer, GameModeValues values)
    {
        writer.WritePropertyName(Name);
        _kind.Write(writer, _get(values));
    }

    internal override GameModeValues Read(SpecReader reader, JObject spec, GameModeValues values) =>
        _with(values, _kind.Read(reader, spec[Name], Name, _get(values)));
}
