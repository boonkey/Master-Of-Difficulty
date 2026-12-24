using System.IO.Compression;
using System.Reflection;

// Usage: patchcheck <MasterOfDifficulty.dll> <game Managed folder>
// Loads the mod and the game's assemblies for reading only (no code runs, Harmony is never called) and checks
// that the Harmony prefix still fits the game: the patched method exists, every prefix parameter matches by
// name and type, GameModeSpec has exactly the [Serialize] properties the mapper knows, and the game still has
// every text the mod reuses.
if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: patchcheck <MasterOfDifficulty.dll> <game Managed folder>");
    return 2;
}

var modPath = Path.GetFullPath(args[0]);
var managed = Path.GetFullPath(args[1]);
var failures = new List<string>();

// The runtime's own core library comes first. The game's mscorlib, netstandard and System.* files are left out,
// so that every game assembly resolves its base types to that one library.
var paths = Directory.GetFiles(RuntimeEnvironmentDir(), "*.dll")
    .Concat(Directory.GetFiles(managed, "*.dll").Where(IsGameAssembly))
    .Append(modPath)
    .Concat(Directory.GetFiles(Path.GetDirectoryName(modPath)!, "*.dll"))
    .Concat(HarmonyPaths())
    .ToList();
var resolver = new PathAssemblyResolver(paths);
using var context = new MetadataLoadContext(resolver, "System.Private.CoreLib");
var mod = context.LoadFromAssemblyPath(modPath);

CheckPatch(mod);
CheckGameModeSpec(context, mod);
CheckGameKeys(context);

if (failures.Count == 0)
{
    Console.WriteLine("patchcheck: OK");
    return 0;
}
foreach (var failure in failures)
{
    Console.Error.WriteLine("FAIL: " + failure);
}
return 1;

void CheckPatch(Assembly modAssembly)
{
    var patchClasses = modAssembly.GetTypes().Where(t => t.GetCustomAttributesData().Any(IsHarmonyPatch)).ToList();
    if (patchClasses.Count == 0)
    {
        failures.Add("no [HarmonyPatch] class found in the mod");
        return;
    }
    foreach (var patch in patchClasses)
    {
        var attribute = patch.GetCustomAttributesData().First(IsHarmonyPatch);
        var args2 = attribute.ConstructorArguments;
        var targetType = args2.Count > 0 ? args2[0].Value as Type : null;
        var methodName = args2.Count > 1 ? args2[1].Value as string : null;
        if (targetType == null || methodName == null)
        {
            failures.Add(patch.Name + ": the [HarmonyPatch] attribute is not (Type, string)");
            continue;
        }
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var targets = targetType.GetMethods(all).Where(m => m.Name == methodName).ToList();
        if (targets.Count != 1)
        {
            failures.Add($"{targetType.FullName}.{methodName}: expected exactly one method, found {targets.Count}");
            continue;
        }
        var target = targets[0];
        Console.WriteLine($"target: {targetType.FullName}.{methodName}({string.Join(", ", target.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");

        var prefix = patch.GetMethod("Prefix", all);
        if (prefix == null)
        {
            failures.Add(patch.Name + ": no Prefix method");
            continue;
        }
        if (!prefix.IsStatic || prefix.ReturnType.FullName != "System.Boolean")
        {
            failures.Add(patch.Name + ".Prefix must be static and return bool");
        }
        foreach (var parameter in prefix.GetParameters())
        {
            CheckPrefixParameter(targetType, target, parameter);
        }
    }
}

void CheckPrefixParameter(Type targetType, MethodInfo target, ParameterInfo parameter)
{
    var name = parameter.Name!;
    if (name.StartsWith("___"))
    {
        // Harmony reads "___" + field name, and the game's private fields start with an underscore.
        var fieldName = name.Substring(3);
        var field = targetType.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field == null)
        {
            failures.Add($"prefix parameter {name}: {targetType.Name} has no field {fieldName}");
        }
        else if (field.FieldType.AssemblyQualifiedName != parameter.ParameterType.AssemblyQualifiedName)
        {
            failures.Add($"prefix parameter {name}: field is {field.FieldType.FullName}, parameter is {parameter.ParameterType.FullName}");
        }
        else
        {
            Console.WriteLine($"field ok: {fieldName} ({field.FieldType.Name})");
        }
        return;
    }
    if (name.StartsWith("__"))
    {
        failures.Add($"prefix parameter {name}: special Harmony parameters are not expected here");
        return;
    }
    var original = target.GetParameters().FirstOrDefault(p => p.Name == name);
    if (original == null)
    {
        failures.Add($"prefix parameter {name}: the target method has no parameter with that name");
    }
    else if (original.ParameterType.AssemblyQualifiedName != parameter.ParameterType.AssemblyQualifiedName)
    {
        failures.Add($"prefix parameter {name}: target has {original.ParameterType.FullName}, prefix has {parameter.ParameterType.FullName}");
    }
    else
    {
        Console.WriteLine($"parameter ok: {name} ({original.ParameterType.Name})");
    }
}

void CheckGameModeSpec(MetadataLoadContext loadContext, Assembly modAssembly)
{
    var spec = loadContext.LoadFromAssemblyName("Timberborn.NewGameConfigurationSystem").GetType("Timberborn.NewGameConfigurationSystem.GameModeSpec");
    if (spec == null)
    {
        failures.Add("GameModeSpec was not found");
        return;
    }
    var actual = spec
        .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
        .Where(p => p.GetCustomAttributesData().Any(a => a.AttributeType.Name == "SerializeAttribute"))
        .Select(p => p.Name)
        .OrderBy(n => n, StringComparer.Ordinal)
        .ToList();

    // The expected list lives in the mod's GameModeMapper; read it from there so there is one list only.
    var mapper = modAssembly.GetType("MasterOfDifficulty.GameModeMapper")!;
    var knownField = mapper.GetField("KnownProperties", BindingFlags.Static | BindingFlags.NonPublic)!;
    var known = ReadStringArrayInitializer(mapper, knownField);
    Console.WriteLine($"GameModeSpec [Serialize] properties: {actual.Count}");
    var missing = known.Except(actual).ToList();
    var added = actual.Except(known).ToList();
    if (actual.Count != 23 || known.Count != 23 || missing.Count > 0 || added.Count > 0)
    {
        failures.Add($"GameModeSpec: {actual.Count} properties, mapper knows {known.Count}. Missing: [{string.Join(", ", missing)}]. New: [{string.Join(", ", added)}]");
    }
}

void CheckGameKeys(MetadataLoadContext loadContext)
{
    var core = loadContext.LoadFromAssemblyPath(Path.Combine(Path.GetDirectoryName(modPath)!, "MasterOfDifficulty.Core.dll"));
    var keys = core.GetType("MasterOfDifficulty.Core.GameKeys", throwOnError: true)!
        .GetFields(BindingFlags.Static | BindingFlags.Public)
        .Where(f => f.IsLiteral)
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToList();
    var zipPath = Path.GetFullPath(Path.Combine(managed, "..", "StreamingAssets", "Modding", "Localizations.zip"));
    if (!File.Exists(zipPath))
    {
        failures.Add("game texts not found: " + zipPath);
        return;
    }
    using var zip = ZipFile.OpenRead(zipPath);
    var entry = zip.GetEntry("enUS.csv");
    if (entry == null)
    {
        failures.Add("enUS.csv is not in " + zipPath);
        return;
    }
    // An ID is the first cell of its line. A text with line breaks cannot look like one of our keys followed by a comma.
    using var reader = new StreamReader(entry.Open());
    var ids = reader.ReadToEnd().Split('\n').Select(line => line.Split(',')[0]).ToHashSet();
    Console.WriteLine($"game text keys: {keys.Count}");
    if (keys.Count == 0)
    {
        failures.Add("no game text keys were found, so none were checked");
    }
    foreach (var key in keys.Where(k => !ids.Contains(k)))
    {
        failures.Add("game text key not found: " + key);
    }
}

// MetadataLoadContext cannot run code or resolve tokens, so the names are read from the string literals in the
// static constructor's IL (every ldstr, via the file's own metadata).
List<string> ReadStringArrayInitializer(Type type, FieldInfo field)
{
    var cctor = type.TypeInitializer ?? throw new InvalidOperationException("GameModeMapper has no static constructor");
    var il = cctor.GetMethodBody()!.GetILAsByteArray()!;
    using var pe = new System.Reflection.PortableExecutable.PEReader(File.OpenRead(modPath));
    var metadata = System.Reflection.Metadata.PEReaderExtensions.GetMetadataReader(pe);
    var names = new List<string>();
    for (var i = 0; i < il.Length; i++)
    {
        if (il[i] == 0x72 && i + 4 < il.Length) // ldstr <metadata token>
        {
            var token = BitConverter.ToInt32(il, i + 1);
            names.Add(metadata.GetUserString(System.Reflection.Metadata.Ecma335.MetadataTokens.UserStringHandle(token & 0x00FFFFFF)));
            i += 4;
        }
    }
    return names;
}

static bool IsGameAssembly(string path)
{
    var name = Path.GetFileName(path);
    return name != "mscorlib.dll" && name != "netstandard.dll" && !name.StartsWith("System.", StringComparison.Ordinal);
}

static bool IsHarmonyPatch(CustomAttributeData a) => a.AttributeType.FullName == "HarmonyLib.HarmonyPatch";

static string RuntimeEnvironmentDir() => System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory();

static IEnumerable<string> HarmonyPaths()
{
    var workshop = @"C:\Program Files (x86)\Steam\steamapps\workshop\content\1062090\3284904751\0Harmony.dll";
    return File.Exists(workshop) ? new[] { workshop } : Array.Empty<string>();
}
