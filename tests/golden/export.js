// Runs inside docs/mockup/index.html (served by serve.py as /golden.html) after the mockup's own script.
// Builds the 3 stock presets plus 200 random modes, runs them through the mockup's own `effective` and
// `stats`, and posts two files:
//   /golden -> weather.json  every number the C# WeatherStats exposes, for all 203 modes
//   /texts  -> texts.json    the visible weather texts of the 3 presets and the first 20 random modes
// The mockup keeps its functions global but its const/let variables private. So the stock presets and the
// small text helpers are read from the mockup's own source, and the mode under test is loaded through the
// page's real "Import / export" dialog, which makes the page render exactly what a player would see.
(async () => {
  const log = m => fetch('/log', { method: 'POST', body: String(m) }).catch(() => {});
  const post = (url, data) => fetch(url, { method: 'POST', body: JSON.stringify(data) });
  window.addEventListener('error', e => log('page error: ' + e.message));
  try {
    await run();
    log('export finished');
  } catch (e) {
    log('export FAILED: ' + (e && e.stack || e));
  }

  async function run() {
    const F = Math.fround;
    const source = document.scripts[0].textContent;

    // ---- modes ----
    // Values the game stores as float are rounded to float, as the C# side will read them.
    const FLOAT_KEYS = ['FoodConsumption', 'WaterConsumption', 'DroughtDurationHandicapMultiplier', 'ChanceForBadtide',
      'BadtideDurationHandicapMultiplier', 'InjuryChance', 'DemolishableRecoveryRate'];
    const FLOAT_RANGES = ['AdultAgeProgress', 'ChildAgeProgress'];
    const asFloats = spec => {
      const s = JSON.parse(JSON.stringify(spec));
      FLOAT_KEYS.forEach(k => { s[k] = F(s[k]); });
      FLOAT_RANGES.forEach(k => { s[k] = { Min: F(s[k].Min), Max: F(s[k].Max) }; });
      return s;
    };
    const stockSource = source.match(/const STOCK=(\[[\s\S]*?\n\]);/);
    if (!stockSource) throw new Error('STOCK not found in the mockup');
    const STOCK = (0, eval)('(' + stockSource[1] + ')');
    const modes = STOCK.map(s => ({ name: s.name, dOn: true, bOn: true, spec: asFloats(s.spec) }));

    function mulberry32(a) {
      return () => {
        a |= 0; a = a + 0x6D2B79F5 | 0;
        let t = Math.imul(a ^ a >>> 15, 1 | a);
        t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
        return ((t ^ t >>> 14) >>> 0) / 4294967296;
      };
    }
    const rand = mulberry32(20261218);
    const int = (a, b) => a + Math.floor(rand() * (b - a + 1)); // inclusive
    const intRange = (a, b) => { const x = int(a, b), y = int(a, b); return { Min: Math.min(x, y), Max: Math.max(x, y) }; };
    const percent = (a, b) => F(int(a, b) / 100);
    const percentRange = () => { const x = int(0, 100), y = int(0, 100); return { Min: F(Math.min(x, y) / 100), Max: F(Math.max(x, y) / 100) }; };
    // a hazard length: sometimes zero, sometimes with min 0, otherwise 1..40 days
    const hazardLength = () => {
      if (rand() < 0.08) return { Min: 0, Max: 0 };
      const min = rand() < 0.12 ? 0 : int(1, 25);
      return { Min: min, Max: min + int(0, 40 - min) };
    };
    const chance = () => { const r = rand(); return r < 0.08 ? 0 : r < 0.16 ? 1 : percent(1, 99); };
    for (let i = 0; i < 200; i++) {
      const tMin = int(3, 25);
      const spec = {
        StartingAdults: int(1, 250),
        AdultAgeProgress: percentRange(),
        StartingChildren: int(0, 250),
        ChildAgeProgress: percentRange(),
        FoodConsumption: percent(10, 1000),
        WaterConsumption: percent(10, 1000),
        StartingFood: int(0, 999999),
        StartingWater: int(0, 999999),
        TemperateWeatherDuration: { Min: tMin, Max: tMin + int(0, Math.min(15, 40 - tMin)) },
        DroughtDuration: hazardLength(),
        DroughtDurationHandicapMultiplier: percent(0, 100),
        DroughtDurationHandicapCycles: rand() < 0.15 ? 0 : int(1, 20),
        CyclesBeforeRandomizingBadtide: int(0, 12),
        ChanceForBadtide: chance(),
        BadtideDuration: hazardLength(),
        BadtideDurationHandicapMultiplier: percent(0, 100),
        BadtideDurationHandicapCycles: rand() < 0.15 ? 0 : int(1, 20),
        InjuryChance: percent(0, 1000),
        DemolishableRecoveryRate: percent(0, 100),
      };
      modes.push({ name: 'Random ' + (i + 1), dOn: rand() < 0.8, bOn: rand() < 0.8, spec });
    }

    // ---- numbers (weather.json) ----
    // JSON has no Infinity or NaN: those become null (and so does anything undefined).
    const num = x => (typeof x === 'number' && Number.isFinite(x)) ? x : null;
    const share = h => ({
      mass: num(h.mass), avg: num(h.avg), min: num(h.min), max: num(h.max),
      occLo: num(h.occLo), occMed: num(h.occMed), occHi: num(h.occHi),
    });
    const cycle = c => ({
      number: c.c, badtideChance: num(c.p), drought: share(c.dr), badtide: share(c.bd),
      temperateAvg: num(c.tAvg), hazardAvg: num(c.hAvg),
    });
    const limit = l => ({ never: !!l.never, endless: !!l.endless, half: l.half ?? null, stop: l.stop ?? null });
    const length = L => ({ min: num(L.min), max: num(L.max), avg: num(L.avg) });
    const occurrence = w => ({ mass: num(w.mass), lo: w.lo ?? null, med: w.med ?? null, hi: w.hi ?? null });

    function numbers(name, mode) {
      const values = effective(mode);
      const st = stats(values), M = st.model;
      const ks = Array.from({ length: 16 }, (_, i) => i + 1);
      return {
        name,
        values,
        longestDry: num(st.D), longestDrought: num(st.maxD), longestBadtide: num(st.maxB),
        waterNeeded: num(st.h), depth: num(st.depth),
        firstCycle: cycle(st.c1),
        settledTemperateAvg: num(st.cs.tAvg), settledHazardAvg: num(st.cs.hAvg),
        settledCycle: st.settledC ?? null,
        longRunShare: num(st.share),
        firstBadtideCycle: st.firstBad ?? null,
        firstBadtideChance: num(st.firstChance),
        firstBadtideLength: length(st.firstBadLen),
        safeMin: num(st.safeMin), safeAvg: num(st.safeAvg),
        droughtStreak: limit(st.limits.d), badtideStreak: limit(st.limits.b),
        horizon: M.horizon,
        timeline: st.cycles.map(c => ({
          cycle: cycle(c), start: num(c.start), hazardStart: num(c.hStart), end: num(c.end),
          hazardStartLo: num(c.hStartLo), hazardStartHi: num(c.hStartHi), endLo: num(c.endLo), endHi: num(c.endHi),
        })),
        lengths: { drought: ks.map(k => length(M.lenK(1, k))), badtide: ks.map(k => length(M.lenK(2, k))) },
        when: { drought: ks.map(k => occurrence(M.when(1, k))), badtide: ks.map(k => occurrence(M.when(2, k))) },
      };
    }
    const weather = modes.map(m => numbers(m.name, { dOn: m.dOn, bOn: m.bOn, spec: m.spec }));
    await post('/golden', weather);
    log('weather.json posted: ' + weather.length + ' modes');

    // ---- texts (texts.json) ----
    const byId = id => document.getElementById(id);
    const text = el => el.textContent.replace(/\s+/g, ' ').trim();
    const titles = els => [...els].map(e => e.getAttribute('title'));

    // The page computes the notes under the two length charts but does not show them. Re-run the page's own
    // renderWeatherViz with one line added that keeps the note. The small helpers it needs are copied from the page source.
    const helper = name => {
      const m = source.match(new RegExp('^const ' + name + '=.*$', 'm'));
      if (!m) throw new Error('helper ' + name + ' not found');
      return m[0];
    };
    const patched = renderWeatherViz.toString()
      .replace('const chart=(id,on,full,N0,note)=>{', 'const chart=(id,on,full,N0,note)=>{__notes[id]=note;');
    if (!patched.includes('__notes[id]=note')) throw new Error('renderWeatherViz changed: cannot capture notes');
    const vizWithNotes = new Function('whenTxt', '__notes',
      ['DAYS', 'pct', 'ord', 'rangeTxt'].map(helper).join('\n') +
      "\nconst $=id=>document.getElementById(id);\nreturn (" + patched + ');');

    const loadMode = (name, m) => {
      byId('bIO').click();
      byId('io').value = JSON.stringify({ schema: 1, name, droughtEnabled: m.dOn, badtideEnabled: m.bOn, GameModeSpec: m.spec });
      byId('ioImp').click();
      if (byId('ioErr') && byId('ioErr').textContent) throw new Error('import failed for ' + name);
    };
    const tileIds = ['depth', 'firstCycle', 'laterCycles', 'badtides'];
    const tileOf = (el, i) => {
      const sub = el.querySelector('.sub');
      const keys = [...el.querySelectorAll('.keys span')];
      const q = sel => { const e = el.querySelector(sel); return e ? text(e) : null; };
      return {
        id: tileIds[i],
        label: q('.lb'),
        value: q('.v'),
        detail: sub ? text(sub) : keys.length ? keys.map(text).join(' | ') : null,
        comparison: q('.cmp'),
        title: el.getAttribute('title'),
        detailTitles: titles(el.querySelectorAll('.keys span')),
      };
    };
    const dlg = byId('dlg');
    const openDialog = button => { byId(button).click(); const lines = [...dlg.querySelectorAll('.help')]; return lines[0]; };

    const texts = [];
    for (let i = 0; i < 23; i++) {
      const m = modes[i];
      loadMode('Text ' + m.name, m);
      const values = effective({ dOn: m.dOn, bOn: m.bOn, spec: m.spec });
      const notes = {};
      vizWithNotes(window.whenTxt, notes)(values, stats(values));

      const help = openDialog('tlHelp');
      const helpRows = [...help.querySelectorAll('tbody tr')].map(tr => [...tr.children].map(text));
      dlg.close();
      const tip = openDialog('tlTip');
      const tipLines = [...tip.querySelectorAll('p, li')].map(text);
      dlg.close();

      texts.push({
        name: m.name,
        droughtsOn: m.dOn,
        badtidesOn: m.bOn,
        values,
        tiles: [...byId('stats').children].map(tileOf),
        segmentTips: titles(byId('track').querySelectorAll('.seg')),
        droughtBarTips: titles(byId('wv0').querySelectorAll('.cy')),
        badtideBarTips: titles(byId('wv1').querySelectorAll('.cy')),
        droughtNote: notes[1] ?? null,
        badtideNote: notes[2] ?? null,
        chartText: [text(byId('wv0')), text(byId('wv1'))],
        helpRows,
        tip: tipLines,
      });
    }
    await post('/texts', texts);
    log('texts.json posted: ' + texts.length + ' modes');
  }
})();
