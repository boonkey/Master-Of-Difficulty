"""Compares the settings a new game got (written to Player.log by the game) with the save made right after it started.

usage: check_save.py <Player.log> <save.timber>      prints JSON: {"mode": {...}, "checks": [{name, expected, actual, ok}]}
"""
import json, re, sys, zipfile


def modes(log):
    """Every 'Starting new game' block in the log, as field -> text."""
    found, block = [], None
    for line in log.splitlines():
        if line.startswith("Starting new game at"):
            block = {}
            found.append(block)
        elif block is not None:
            for key, value in re.findall(r"(\w+): (.+)$", line[line.find("GameMode: ") + 10:] if "GameMode: " in line else line):
                block[key] = value.strip()
            if "DemolishableRecoveryRate" in block:
                block = None
    return found


def main(log_path, save_path):
    log = open(log_path, encoding="utf-8", errors="replace").read()
    mode = modes(log)[-1]
    world = json.loads(zipfile.ZipFile(save_path).read("world.json"))
    s = world["Singletons"]
    low = lambda k: float(mode[k].split(" - ")[0])
    high = lambda k: float(mode[k].split(" - ")[1])
    num = lambda k: float(mode[k])
    drought, badtide, temperate = s["DroughtWeather"], s["BadtideWeather"], s["TemperateWeatherDurationService"]
    templates = [e.get("Template") for e in world["Entities"]]
    expected = [
        ("TemperateWeatherDuration min", low("TemperateWeatherDuration"), temperate["MinTemperateWeatherDuration"]),
        ("TemperateWeatherDuration max", high("TemperateWeatherDuration"), temperate["MaxTemperateWeatherDuration"]),
        ("DroughtDuration min", low("DroughtDuration"), drought["MinDroughtDuration"]),
        ("DroughtDuration max", high("DroughtDuration"), drought["MaxDroughtDuration"]),
        ("DroughtDurationHandicapMultiplier", num("DroughtDurationHandicapMultiplier"), drought["HandicapMultiplier"]),
        ("DroughtDurationHandicapCycles", num("DroughtDurationHandicapCycles"), drought["HandicapCycles"]),
        ("CyclesBeforeRandomizingBadtide", num("CyclesBeforeRandomizingBadtide"), badtide["CyclesBeforeRandomizing"]),
        ("ChanceForBadtide", num("ChanceForBadtide"), badtide["ChanceBadtideWeather"]),
        ("BadtideDuration min", low("BadtideDuration"), badtide["MinBadtideWeatherDuration"]),
        ("BadtideDuration max", high("BadtideDuration"), badtide["MaxBadtideWeatherDuration"]),
        ("BadtideDurationHandicapMultiplier", num("BadtideDurationHandicapMultiplier"), badtide["HandicapMultiplier"]),
        ("BadtideDurationHandicapCycles", num("BadtideDurationHandicapCycles"), badtide["HandicapCycles"]),
        ("FoodConsumption", num("FoodConsumption"), s["NeedModificationService"]["FoodConsumption"]),
        ("WaterConsumption", num("WaterConsumption"), s["NeedModificationService"]["WaterConsumption"]),
        ("DemolishableRecoveryRate", num("DemolishableRecoveryRate"), s["GoodRecoveryRateService"]["DemolishableRecoveryRate"]),
        ("InjuryChance", num("InjuryChance"), s["EffectProbabilityService"]["InjuryChanceModifier"]),
        ("StartingAdults", num("StartingAdults"), templates.count("BeaverAdult")),
        ("StartingChildren", num("StartingChildren"), templates.count("BeaverChild")),
    ]
    checks = [{"name": n, "expected": e, "actual": a, "ok": abs(e - a) < 1e-4} for n, e, a in expected]
    print(json.dumps({"mode": mode, "checks": checks}, indent=1))
    return 0 if all(c["ok"] for c in checks) else 1


if __name__ == "__main__":
    sys.exit(main(*sys.argv[1:3]))
