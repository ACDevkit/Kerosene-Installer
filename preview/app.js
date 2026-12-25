'use strict';
const $ = id => document.getElementById(id), version = '0.15.0-alpha', old = '0.13.1-alpha';
const paths = {
  scan:
      'M3 8V5a2 2 0 0 1 2-2h3m8 0h3a2 2 0 0 1 2 2v3m0 8v3a2 2 0 0 1-2 2h-3M8 21H5a2 2 0 0 1-2-2v-3M2 12h20M7 8h10M7 16h10',
  shield: 'M12 2 3.5 5.5V11q0 7 8.5 11 8.5-4 8.5-11V5.5ZM8.5 11.5l2.5 2.6 4.9-5',
  layers: 'm12 2 10 5-10 5L2 7zM2 12l10 5 10-5M2 17l10 5 10-5',
  x: 'M6 6l12 12M18 6 6 18',
  right: 'M5 12h14m-6-6 6 6-6 6',
  left: 'M19 12H5m6-6-6 6 6 6',
  down: 'm6 9 6 6 6-6',
  chev: 'm9 6 6 6-6 6',
  check: 'm4 12 5 5L20 6',
  circle: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0M7.5 12l3 3 6-6',
  warn: 'M10.4 4a1.9 1.9 0 0 1 3.2 0l8 14a1.9 1.9 0 0 1-1.6 2.8H4A1.9 1.9 0 0 1 2.4 18zM12 9v4m0 3v.5',
  help: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0M9 9a3 3 0 0 1 6 0c0 2.5-3 2.3-3 4.5M12 17v.1',
  info: 'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0M12 16v-5m0-3v.1',
  reset: 'M3 4v6h6M3 10a9 9 0 1 1 1 7',
  spin: 'M21 12a9 9 0 1 1-9-9',
  sliders: 'M3 6h4m4 0h10M3 12h10m4 0h4M3 18h4m4 0h10M7 4v4h4V4zm6 6v4h4v-4zm-6 6v4h4v-4z',
  ext: 'M6 18 18 6M7 6h11v11',
  flask: 'M8 3h8M10 3v7L4 20q0 1 1 1h14q1 0 1-1l-6-10V3M8 14h8',
  pc: 'M4 3h16q2 0 2 2v10q0 2-2 2H4q-2 0-2-2V5q0-2 2-2M12 17v4m-5 0h10',
  folder: 'M2 18V5q0-1 2-1h5l3 3h8q2 0 2 2v9q0 2-2 2H4q-2 0-2-2ZM3 10h18',
  update: 'M12 3v12m-5-5 5 5 5-5M4 16v3a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-3',
  repair: 'M20 4l-4 4-3-3 4-4a6 6 0 0 0-7 8L3 16a3 3 0 0 0 5 5l7-7a6 6 0 0 0 5-10Z',
  add: 'M12 5v14M5 12h14',
  remove: 'M3 6h18M9 6V3h6v3M6 6l1 15h10l1-15m-8 3v9m4-9v9',
  save: 'M5 3h11l5 5v13H3V3zM7 3v6h9V3M7 21v-8h10v8',
  lock: 'M5 10h14v11H5ZM8 10V7a4 4 0 0 1 8 0v3',
  pad: 'M7 6h10c3 0 4 4 5 11 0 4-3 3-5 0l-1-1H8l-1 1c-2 3-5 4-5 0C3 10 4 6 7 6ZM6 11h4M8 9v4m7-1h.2m2.6-2h.2',
  upload: 'M12 16V4m-5 5 5-5 5 5M4 20h16',
  pause: 'M8 5v14m8-14v14',
  play: 'M7 5l12 7-12 7z',
};
function ic(n, cl = '') {
  return '<svg aria-hidden="true" class="' + cl +
      '" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="' +
      paths[n] + '"/></svg>'
}
document.querySelectorAll('[data-icon]').forEach(a => a.innerHTML = ic(a.dataset.icon));
const esc = s => String(s)
                     .replaceAll('&', '&amp;')
                     .replaceAll('<', '&lt;')
                     .replaceAll('>', '&gt;')
                     .replaceAll('"', '&quot;');
const btn = (action, label, cls = '', disabled = false) => '<button type="button" data-a="' + action +
    '" class="' + cls + '" ' + (disabled ? 'disabled' : '') + '>' + label + '</button>';
const link = (url, t) =>
    '<a target="_blank" rel="noopener noreferrer" href="' + url + '">' + t + ' ' + ic('ext') + '</a>';
const info = (s, kind = '') => '<div class="info ' + kind + '" role="note">' +
    ic(kind == 'warn'        ? 'warn' :
           kind == 'success' ? 'circle' :
                               'info') +
    '<div>' + s + '</div></div>';
const line = (s, right = '', i = 'circle', color = 'ok') =>
    '<div class="line">' + ic(i, color) + '<span>' + s + '</span><b>' + right + '</b></div>';
// A row in the style of the in-game menu. The accent bar marks the row under the pointer or the focus.
const row = (a, i, t, d, count = '', main = false) =>
    btn(a,
        '<div class="details"><h3>' + t + '</h3><p>' + d + '</p></div>' +
            (count ? '<span class="count">' + count + '</span>' : '') + ic('chev'),
        'actionrow' + (main ? ' main' : ''));
const plural = (n, s) => n + ' ' + s + (n === 1 ? '' : 's');
// Where an emulator stands, in words and a glyph (never colour alone), and the one thing it needs, if anything.
const status = t => !t.v ? {icon: 'add', cls: 'muted', text: 'No Kerosene yet'} :
    t.damaged ? {icon: 'warn', cls: 'amber', text: 'Kerosene ' + t.v + ', missing files'} :
    t.v === old ? {icon: 'update', cls: 'amber', text: 'Update available: ' + t.v + ' to ' + version} :
                  {icon: 'check', cls: 'ok', text: 'Up to date, ' + t.v};
// ViceHook in the examples: older copies of Kerosene came with an older one.
const hookNow = '0.33.0';
const hookOf = t => t.hook || (t.v === old ? '0.27.0' : hookNow);
const nextStep = t => !t.v ? 'add' : t.v === old ? 'update' : t.damaged ? 'repair' : '';
const rank = t => nextStep(t) && t.v ? 0 : t.v ? 1 : 2;
// One emulator: the whole row opens its page; the action it needs sits on top of it as its own button.
function emuRow(i) {
  const t = targets[i], st = status(t), next = nextStep(t);
  const label = next === 'add' ? 'Install' : next === 'update' ? 'Update' : next === 'repair' ? 'Repair' : '';
  return '<div class="emu' + (next ? ' needs' : '') + '">' +
      btn('emu:' + i, ic(st.icon, st.cls) + '<span class="details"><strong>' + esc(t.n) + '</strong><span class="' +
          (st.cls === 'amber' ? 'now' : 'muted') + '">' + st.text + '</span></span>' + ic('chev'), 'emurow') +
      (next ? '<button type="button" data-a="emu-' + next + ':' + i + '" class="secondary small" aria-label="' + label +
                  ' Kerosene on ' + esc(t.n) + '">' + label + '</button>' : '') + '</div>'
}
const heading = (t, d) => '<h1 tabindex="-1">' + t + '</h1><p class="lead">' + d + '</p>';
const section = t => '<h3 class="section">' + t + '</h3>';
const scenarios = [
  ['fresh', 'layers', 'Fresh install', 'Two emulators, no Kerosene'],
  ['mixed', 'scan', 'Mixed setup', 'Update LARP and install on VODKA'],
  ['maintenance', 'repair', 'Maintenance', 'Update, repair, add or remove'],
  ['addons', 'layers', 'Install addons only', 'Add two example plugins to a working copy'],
  ['none', 'folder', 'No matches', 'Choose a folder manually'],
  ['open', 'pad', 'Game running', 'Close the simulated game and retry'],
  ['conflict', 'warn', 'Loader conflict', 'Back up another loader or skip the target'],
  ['locked', 'lock', 'Read-only folder', 'Resolve a write permission problem'],
  ['failure', 'reset', 'Interrupted install', 'Roll back the changes and try again'],
  ['installer', 'update', 'Installer update', 'A newer Kerosene Installer is out']
];
// The example's newer installer: one patch above this one.
const setupNext = setupVersion.replace(/\d+$/, n => +n + 1);
const names = [
  'LARP', 'VODKA', 'VIctory', 'Darner', 'Nerr', 'LARP-AMD', 'VODKA-RDNA', 'GIMZZY', 'LARP-More-Better',
  'LarpCity', 'bandaid', 'MiniXS', 'SHADDER', 'foxhound', 'Ocean Drive',
  'VIctory - Bogdy', 'Nerr 7', 'DarlingLucia', 'Vodka Continued', 'Tequila'
];
const key = n => n === 'Darner'                        ? 'F6' :
    n === 'Nerr'                                       ? 'F5' :
    n === 'Nerr 7'                                     ? 'F11' :
    n === 'DarlingLucia'                               ? 'F9' :
    ['VIctory', 'foxhound', 'Ocean Drive'].includes(n) ? 'F7' :
                                                         'F4';
const pack = n => ['F7', 'F6', 'F9'].includes(key(n)) || n === 'VIctory - Bogdy' ? 'VIctory / Darner' : 'LARP';
const folder = n => (n === 'VODKA' ? 'E:' : 'D:') + '\\Games\\' + n;
const make = (n, v = '', path = folder(n)) => ({
  n,
  path,
  v,
  damaged: false,
  shared: false,
  conflict: false,
  consent: false,
  locked: false,
  running: false,
  backup: false,
  replace: false
});
let scene, screen, targets, sel, action, terms, tab, stack, logVisible, attempt, timer, scanning,
    done, rollback, progress, emu = 0, chosen = false, cameFrom = -1;
const selected = () => targets.filter(t => sel.has(t));
const installed = () => targets.filter(t => t.v);
// Two addons and a theme, as the installer would find them in the Addons and Themes folders beside it.
const sample = ['Night Drive', 'Photo Tools', 'Neon Nights'];
const isTheme = i => i === 2;
const sampleFile = i => isTheme(i) ? 'Themes\\Neon Nights\\theme.ini' :
    'Addons\\' + sample[i] + '\\' + sample[i].replaceAll(' ', '') + '.asi';
// The Workshop, as kerosene.gg lists it: made-up examples here. The installer reads the real, signed list.
const shop = [
  {id: 'ocean-glow', type: 'theme', name: 'Ocean Glow', by: 'Palm Club', v: '1.2.0', dl: 812, updated: '2026-12-12',
   sum: 'Teal water, a pink sky and a chrome selection bar.', tags: ['teal', 'chrome'], staff: true},
  {id: 'midnight-chrome', type: 'theme', name: 'Midnight Chrome', by: 'Rook', v: '2.0.1', dl: 455, updated: '2026-12-02',
   sum: 'Black glass panels, a silver accent and soft menu sounds.', tags: ['dark', 'sounds']},
  {id: 'stunt-cam', type: 'addon', name: 'Stunt Cam', by: 'Rook', v: '0.9.0', dl: 1290, updated: '2026-12-15',
   sum: 'Replay your last jump from three camera angles.', tags: ['camera', 'vehicles'], needs: 'camera-kit'},
  {id: 'camera-kit', type: 'addon', name: 'Camera Kit', by: 'Palm Club', v: '1.1.0', dl: 2034, updated: '2026-11-28',
   sum: 'Camera tools that other addons build on.', tags: ['library', 'camera'], staff: true},
  {id: 'traffic-plus', type: 'addon', name: 'Traffic Lights Plus', by: 'Vice Mods', v: '0.4.2', dl: 640, updated: '2026-12-09',
   sum: 'Traffic lights that drivers actually stop at.', tags: ['traffic', 'world']}
];
const shopItem = id => shop.find(s => s.id === id);
let picked = new Set(), wsTab = 'theme', wsQuery = '', wsStaff = false, switchesOpen = false;
// The menu's Workshop switches. The example copies have it on, looking for updates and updating themes.
const menu = {on: true, start: true, themes: true};
let plugins, trust, drafts, wear;
const needsTrust = () => [...plugins].some(i => !isTheme(i)) || [...picked].some(id => shopItem(id).type === 'addon');
function clearOptions() {
  plugins = new Set();
  picked = new Set();
  trust = false;
  wear = null;
  drafts = new Map()
}
// Each location keeps its own draft through Back, rescans and changes to the selection.
function preferences(t) {
  if (!drafts.has(t)) drafts.set(t, {updates: t.updates ?? true, autoAddons: t.autoAddons ?? false});
  return drafts.get(t)
}
function setting(id) {
  const values = new Set(selected().map(t => preferences(t)[id]));
  return values.size === 1 ? values.values().next().value : null
}
function updateSummary({updates, autoAddons}) {
  return 'Update checks ' + (updates ? 'on' : 'off') + '. Automatic Workshop addon updates ' +
      (autoAddons ? 'on' : 'off')
}
const verbs = {
  setup: 'Install',
  update: 'Update',
  repair: 'Repair',
  remove: 'Uninstall',
  add: 'Install',
  addons: 'Install addons'
};
const op = t => action === 'addons' ? 'Addons only' :
    action === 'remove'             ? 'Uninstall' :
    action === 'repair'             ? 'Repair' :
    !t.v                            ? 'Install' :
    t.v === version                 ? 'Repair' :
                                      'Update';
function taskVerb() {
  const locations = selected();
  const ops = new Set(locations.map(op));
  if (ops.size > 1) return 'Apply changes';
  return action === 'setup' && locations.length ? op(locations[0]) : verbs[action]
}
function plan(t) {
  if (action === 'addons') return 'Keep v' + t.v;
  if (action === 'remove') return 'Remove v' + t.v;
  return op(t) + ' ' + (t.v && t.v !== version ? 'v' + t.v + ' → ' : '') + 'v' + version
}
const targetLabel = (t, note = '') => '<strong>' + t.n + '</strong>' +
    (note ? '<span class="tag"> &nbsp; ' + note + '</span>' : '') + '<div class="path">' + esc(t.path) + '</div>';
const isBad = t => t.running || t.locked || (t.conflict && !t.consent);
function init(s = 'fresh') {
  $('update').hidden = s !== 'installer';
  stop();
  switchesOpen = wsStaff = false;
  scene = s;
  targets = s === 'none' ? [] : [make('LARP'), make('VODKA')];
  clearOptions();
  if (s === 'mixed' || s === 'maintenance' || s === 'addons') targets[0].v = old;
  if (s === 'mixed') Object.assign(targets[0], {updates: false, autoAddons: true});
  if (s === 'addons') {
    action = 'addons';
    sel = new Set([targets[0]]);
    stack = ['welcome'];
    terms = false;
    attempt = 0;
    tab = 0;
    done = [];
    show('select');
    return
  }
  if (s === 'maintenance') {
    Object.assign(targets[1], {v: version, damaged: true, shared: true});
    targets[0].backup = true;
    targets.push(make('Darner'))
  }
  if (s === 'open') targets[0].running = true;
  if (s === 'locked') targets[1].locked = true;
  if (s === 'conflict') targets[1].conflict = true;
  terms = false;
  attempt = 0;
  tab = 0;
  action = 'setup';
  stack = [];
  sel = new Set(targets);
  done = [];
  show('welcome')
}
function stop() {
  clearInterval(timer);
  scanning = false
}
function go(next) {
  stack.push(screen);
  show(next)
}
function back() {
  stop();
  if (screen === 'emulator') cameFrom = emu;
  show(stack.pop() || 'welcome')
}
function show(next) {
  screen = next;
  render();
  $('content').scrollTop = 0;
  // Back from an emulator's page lands on its row; any other page starts at its heading.
  const row = screen === 'welcome' && cameFrom >= 0 && document.querySelector('[data-a="emu:' + cameFrom + '"]');
  cameFrom = -1;
  const h = row || document.querySelector('h1');
  if (h) h.focus({preventScroll: !row})
}
// The steps of the current task, drawn in the rail like the rows of the menu.
function panel(label, html, controls) {
  const stages = ['terms', 'select', 'options', 'review', 'finish'].filter(
      s => (s !== 'terms' || !['remove', 'addons'].includes(action)) &&
          (s !== 'options' || action !== 'remove'));
  const step = ['welcome', 'emulator', 'closed', 'emptyAddons'].includes(screen) ? -1 :
      stages.indexOf(['progress', 'failed'].includes(screen) ? 'finish' : screen === 'workshop' ? 'options' : screen);
  const last = action === 'remove' ? 'Uninstall' : action === 'addons' ? 'Add' :
      action === 'update' ? 'Update' : action === 'repair' ? 'Repair' : 'Install';
  const names = {terms: 'Licence', select: 'Emulators', options: 'Addons and themes', review: 'Review', finish: last};
  $('rail').classList.toggle('steps', step >= 0);
  $('steps').innerHTML = step < 0 ? '' :
      '<span class="sr">Step ' + (step + 1) + ' of ' + stages.length + ': ' + names[stages[step]] + '</span>' +
      '<ol aria-hidden="true">' + stages.map((s, j) => '<li class="' + (j === step ? 'now' : j < step ? 'done' : '') +
      '">' + names[s] + (j < step ? ic('check') : '') + '</li>').join('') + '</ol>';
  $('content').innerHTML = '<article' + (screen === 'welcome' ? ' class="welcome"' : '') + '>' + html + '</article>';
  $('foot').innerHTML = controls;
}
const hint = s => '<span class="hint" id="hint">' + s + '</span>';
const space = '<div class="spacer"></div>';
function switchSummary() {
  if (!menu.on) return 'Off. The menu\'s Workshop doesn\'t go online until it\'s turned on.';
  if (!menu.start) return 'On. It doesn\'t look for updates when the game starts.';
  const auto = [menu.themes ? 'themes' : '', setting('autoAddons') ? 'addons' : ''].filter(Boolean);
  return 'On. It looks for updates when the game starts' +
      (auto.length ? ' and updates ' + auto.join(' and ') + ' by itself.' : ' and waits for you to install them.')
}
// The Workshop's cards: a picture, the name, who made it, and where it stands.
function cards() {
  const q = wsQuery.trim().toLowerCase();
  const list = shop.filter(s => s.type === wsTab && (!wsStaff || s.staff) &&
      (!q || [s.name, s.by, s.sum, s.tags.join(' ')].join(' ').toLowerCase().includes(q)))
      .sort((a, b) => b.dl - a.dl);
  if (!list.length) return '<p class="muted">' + (q ? 'Nothing matches “' + esc(wsQuery.trim()) + '”.' : 'No staff picks here yet.') + '</p>';
  return list.map(s => btn('wsitem:' + s.id, '<span class="pic pic-' + s.id + '"></span><span class="cbody"><strong>' + s.name +
      '</strong><span class="muted">By ' + s.by + (s.staff ? ' <b class="staff">Staff pick</b>' : '') + '</span><span class="sum">' + s.sum + '</span><span class="cfoot"><span>' +
      s.v + ' &nbsp; ' + s.dl.toLocaleString('en') + ' downloads</span>' + (picked.has(s.id) ? '<b class="ok">Added</b>' : '') +
      '</span></span>', 'card')).join('')
}
function nav(a, name, disable = false, why = '') {
  return btn('cancel', 'Cancel') + hint(disable ? why : '') + btn('back', 'Back', 'secondary') +
      btn(a, name, 'primary', disable)
}
// A task. With picks (from an emulator's page, or Update all) the emulators are already chosen.
function start(a, picks) {
  action = a;
  sel = new Set();
  terms = false;
  tab = 0;
  clearOptions();
  if (picks) picks.forEach(t => sel.add(t));
  else if (targets.length === 1 && a !== 'remove' && eligible().length === 1 && !(a === 'setup' && targets[0].v))
    sel.add(targets[0]);
  chosen = !!picks && sel.size > 0;
  go(chosen && a === 'remove' ? 'review' : chosen && a === 'addons' ? 'options' :
     a === 'remove' || a === 'addons' ? 'select' : 'terms')
}
function eligible() {
  return targets.filter(t => {
    if (action === 'setup') return !t.v || t.v === version || t.v === old;
    if (action === 'add') return !t.v;
    if (action === 'update') return t.v === old;
    if (action === 'repair') return t.v === version;
    return !!t.v
  })
}
function locationCount() {
  return sel.size ? sel.size + ' of ' + eligible().length + ' selected' : 'Select at least one emulator.'
}
function noCopies() {
  panel(
      'Offline preview',
      heading('No Kerosene copies found',
              'This example starts without Kerosene. Install it first, or try a scenario with an existing copy.') +
          '<div class="stack" style="margin-top:20px">' +
          row('begin', 'layers', 'Install Kerosene', 'Choose an emulator and check the changes before anything is written.') +
          row('scene:addons', 'flask', 'Try an installed copy',
              'Reset the preview with example installations.') + '</div>',
      btn('cancel', 'Close') + space + btn('back', 'Back', 'secondary'))
}
function render() {
  if (screen === 'welcome') {
    const copies = installed().length, older = targets.filter(t => t.v === old).length,
          fresh = targets.length - copies, workshopFirst = targets.length && !older && !fresh;
    const lead = !targets.length ?
        'The menu and ViceHook for offline story mode, version ' + version + '. The installer didn\'t find an emulator on this PC yet.' :
        !copies ? 'The installer found ' + plural(targets.length, 'emulator') + '. Open one to install Kerosene ' + version +
                      ' on it, or install it on several at once.' :
        (copies === targets.length ? (targets.length === 1 ? 'Kerosene is on your emulator.' :
                                                             'Kerosene is on all ' + targets.length + ' of your emulators.') :
                                     'Kerosene is on ' + copies + ' of your ' + targets.length + ' emulators.') +
            (older ? ' ' + (older === 1 ? 'One can' : older + ' can') + ' be updated to ' + version + '.' : '') +
            ' Open an emulator to see what it has and what you can do.';
    const tool = (a, i, t) => btn(a, ic(i) + '<span>' + t + '</span>', 'tool');
    const order = targets.map((t, i) => i).sort((a, b) => rank(targets[a]) - rank(targets[b]) ||
        targets[a].n.localeCompare(targets[b].n));
    panel(
        'Offline preview',
        heading(targets.length ? 'Your emulators' : 'Set up Kerosene', lead) +
            '<div class="tools">' + (copies && !workshopFirst ? tool('task:addons', 'layers', 'Browse the Workshop') : '') +
            tool('addfolder', 'folder', 'Add a folder…') + tool('rescanhome', 'reset', 'Search again') +
            tool('updates', 'update', 'Check for updates') + '</div>' +
            (targets.length ? '<div class="stack">' + order.map(emuRow).join('') + '</div>' :
                 '<div class="empty"><h3>No emulators found</h3><p>The installer looked in the usual places. If yours is somewhere ' +
                     'else, choose the folder you start the game from and the installer will check it.</p>' +
                     btn('addfolder', 'Choose folder…', 'secondary') + '</div>'),
        btn('cancel', 'Close') + btn('guide', 'Before you start', 'link') + space +
            (older ? btn('updateall', older === 1 ? 'Update' : 'Update all ' + older, 'primary') :
             workshopFirst ? btn('task:addons', 'Browse the Workshop', 'primary') :
                             btn('begin', 'Install Kerosene', 'primary')));
    return
  }
  if (screen === 'emulator') {
    const t = targets[emu], st = status(t), next = nextStep(t);
    const keys = '<span class="key">' + key(t.n) + '</span> in story mode, or <span class="key">RB</span> + <span class="key">D-pad left</span>';
    const fact = (k, v) => '<dt>' + k + '</dt><dd>' + v + '</dd>';
    panel(
        'Emulator',
        heading(esc(t.n), st.text + '.') +
            '<dl class="facts">' + fact('Mods folder', '<span class="path" title="' + esc(t.path) + '">' + esc(t.path) +
                '</span>' + btn('openfolder', 'Open', 'link')) +
            fact('Kerosene', t.v ? t.v + (t.v === old ? ', ' + version + ' is available' : '') : 'Not installed') +
            (t.v ? fact('Opens with', keys) + fact('From the Workshop', 'Nothing yet') : '') + '</dl>' +
            section('What to do') + '<div class="stack">' +
            (next === 'add' ? row('emu-add:' + emu, 'add', 'Install Kerosene',
                'Kerosene ' + version + ' and ViceHook, with addons and themes if you like.', '', true) : '') +
            (next === 'update' ? row('emu-update:' + emu, 'update', 'Update to ' + version,
                'Your settings, saves, addons and themes stay.', '', true) : '') +
            (next === 'repair' ? row('emu-repair:' + emu, 'repair', 'Repair Kerosene',
                'Some of Kerosene\'s files are missing. The installer puts them back.', '', true) : '') +
            (t.v ? row('emu-addons:' + emu, 'layers', 'Add addons or themes',
                'Browse the Workshop or add your own. Kerosene and your settings stay as they are.', '', !next) : '') +
            (t.v === version && next !== 'repair' ? row('emu-repair:' + emu, 'repair', 'Repair Kerosene',
                'Put back Kerosene\'s files that are missing or were changed.') : '') +
            (t.v ? row('emu-hook:' + emu, 'scan', 'Check ViceHook',
                'This emulator has ViceHook ' + hookOf(t) + '. See if there\'s a newer one.') : '') +
            (t.v ? row('emu-remove:' + emu, 'remove', 'Uninstall Kerosene',
                'Remove the menu. Your settings, saves, addons and themes stay.') : '') + '</div>',
        btn('cancel', 'Close') + space + btn('back', 'Back', 'secondary') +
            (next || t.v ? btn('emu-' + (next || 'addons') + ':' + emu,
                               next === 'add' ? 'Install' : next === 'update' ? 'Update' : next === 'repair' ? 'Repair' :
                                                'Add addons or themes', 'primary') : ''));
    return
  }
  if (screen === 'terms') {
    panel(
        'Licence',
        heading(
            'Licence',
            'Kerosene is free and open source, for offline story mode only. These licences come with it.') +
            '<div class="tabs">' +
            ['Kerosene', 'ViceHook', 'Third parties']
                .map((t, i) => btn('tab:' + i, t, i === tab ? 'active' : ''))
                .join('') +
            '</div>' +
            '<pre tabindex="0" aria-label="Licence text">' + esc(docs[tab]) +
            '</pre><label class="agree"><input type="checkbox" id="terms" ' + (terms ? 'checked' : '') +
            '>I accept these licences and will use Kerosene in offline story mode only.</label>',
        nav(chosen ? 'options' : 'locate', 'Next', !terms, 'Accept the licences to continue.'));
    return
  }
  if (screen === 'emptyAddons') return noCopies();
  if (screen === 'select') {
    const many = eligible(), choosing = ['setup', 'add'].includes(action);
    if (!many.length && !choosing) return noCopies();
    let title = choosing    ? 'Choose emulators' :
        action === 'addons' ? 'Choose emulators' :
        action === 'remove' ? 'Choose copies to remove' :
        action === 'update' ? 'Choose copies to update' :
                              'Choose copies to repair';
    const help = action === 'setup' && many.some(t => t.v) ?
        'Pick where Kerosene goes. Copies that have it are updated or repaired, and every file the installer replaces is backed up.' :
        choosing ?
        'Pick where Kerosene goes. Close the game first. Nothing is written until you\'ve reviewed the changes.' :
        action === 'remove' ?
        'The installer removes Kerosene and keeps your settings, saves, addons and themes.' :
        action === 'addons' ?
        'Pick the copies of Kerosene to add to. Kerosene, ViceHook and your settings stay as they are.' :
        action === 'repair' ?
        'The installer puts back files that are missing or were changed in copies of ' + version + '.' :
        'Older copies move to ' + version + '. Your settings, saves, addons and themes stay.';
    panel(
        'Locations',
        heading(!scanning && !many.length ? (action === 'add' ? 'Add another emulator' : 'No emulators found') : title,
                !scanning && !many.length ? 'Add an example folder to continue. This preview can’t search your PC.' : help) +
            (scanning ?
                 '<p class="muted" style="margin-top:4px">Looking for example emulator folders…</p><div class="bar-run"></div>' :
                 (many.length ?
                      '<div class="stack">' +
                          many.map(t => {
                                const badge = t.damaged ? 'Missing files' :
                                    action === 'addons' || action === 'remove' ? 'Kerosene ' + t.v :
                                    !t.v ? 'New install' : t.v === version ? 'Repair ' + t.v : t.v + ' to ' + version;
                                return '<label class="choice"><input type="checkbox" data-index="' +
                                    targets.indexOf(t) + '" ' + (sel.has(t) ? 'checked' : '') +
                                    '><div class="details"><div class="h"><h3>' + t.n + '</h3><span class="tag ' +
                                    (t.damaged ? 'amber' : !t.v ? 'ok' : '') + '">' + badge +
                                    '</span></div><p class="path">' + esc(t.path) + '</p></div></label>'
                              })
                              .join('') +
                          '</div>' :
                      info('Choose <strong>Add folder</strong> and pick an example emulator. In the installer, this is the folder you start the game from.', 'warn')) +
                     (choosing ? section('Add a folder') +
                              '<div class="browse" style="display:flex;gap:16px;align-items:center">' +
                              btn('browse', 'Add folder…', 'small') + btn('rescan', 'Search this PC again', 'link') +
                              '</div>' :
                                 '') +
                     (many.length ? '<div class="muted" role="status" id="count">' + locationCount() + '</div>' : '')),
        nav('options', 'Next', !sel.size || scanning, scanning ? '' : 'Select at least one emulator.'));
    return
  }
  if (screen === 'options') {
    const solo = action === 'addons';
    const option = (id, label, help, fixed, off) => {
      const value = fixed === undefined ? setting(id) : fixed;
      return '<label class="agree option"><input type="checkbox" class="toggle" id="' + id +
          '" aria-describedby="' + id + 'Help" ' + (value ? 'checked' : '') + (off ? ' disabled' : '') + '>' + label +
          '</label><div class="muted optionHelp" id="' + id + 'Help"><strong class="amber" ' +
          (value === null ? '' : 'hidden') + '>Set differently per emulator. </strong>' + help + '</div>'
    };
    let ui =
        heading(
            solo ? 'Addons and themes' : 'Addons, themes and updates',
            solo ? 'Pick from the Workshop or add your own. The installer checks every file before it writes anything.' :
                   'All optional. Pick from the Workshop or add your own, and choose how Kerosene keeps itself up to date.') +
        // The Workshop leads; your own files follow, quieter.
        '<section class="wspanel" aria-labelledby="wsh"><div class="h"><h2 id="wsh">The Workshop</h2><span class="muted">kerosene.gg</span></div>' +
        '<p class="muted">Themes and addons from the community. The Kerosene team checks each release, and it\'s scanned for viruses, before it\'s listed.</p>' +
        '<div class="h2">' + btn('wsopen:theme', 'Browse themes <b>' + shop.filter(s => s.type === 'theme').length + '</b>', 'secondary') +
        btn('wsopen:addon', 'Browse addons <b>' + shop.filter(s => s.type === 'addon').length + '</b>', 'secondary') + '</div></section>' +
        '<div class="stack">' +
        [...picked].map(id => shopItem(id)).map(s => '<div class="item"><div class="details"><h3>' + s.name +
            '<span class="kind">Workshop ' + s.type + ', ' + s.v + '</span></h3><p class="muted">' + s.sum + '</p></div>' +
            btn('wsdrop:' + s.id, ic('x'), 'x') + '</div>').join('') + '</div>' +
        section('Your own') +
        '<div class="drop" title="Folders, ZIPs, .asi plugins or theme .ini files">' + ic('upload') +
        '<span class="muted">Drop files or folders here</span><div class="h">' +
        btn('folders', 'Add folder…') + btn('nearby', 'Find nearby') + '</div></div>' +
        [...plugins].map(i => '<div class="item"><div class="details"><h3>' + sample[i] + '<span class="kind">' +
            (isTheme(i) ? 'Theme, 2 files' : 'Addon, 1 file') + '</span></h3><div class="path">' + sampleFile(i) +
            '</div></div>' + (isTheme(i) ? '<label><input type="checkbox" id="wear" ' + (wear === i ? 'checked' : '') +
            '>Start in this theme</label>' : '') +
            btn('drop:' + i, ic('x'), 'x') + '</div>').join('');
    if (!solo) {
      const mixed = setting('updates') === null || setting('autoAddons') === null;
      ui += (sel.size > 1 ? '<p class="muted" style="margin-top:20px">These apply to all ' + sel.size +
                                ' emulators. <span id="mixedHelp" ' + (mixed ? '' : 'hidden') +
                                '>A dash means they\'re set differently. Leave it, and each keeps its own setting.</span></p>' : '') +
          section('Updates') +
          option(
                'updates', 'Check for Kerosene updates',
                'Kerosene tells you in game when there\'s a new version. You choose when to install.') +
          section('The Workshop in the menu') +
          (switchesOpen ?
               option('wsOn', 'Turn on the Workshop',
                      'Lets the menu browse, install and update themes and addons from kerosene.gg. Off, it doesn\'t go online for them.', menu.on) +
               option('wsStart', 'Look for updates when the game starts', 'One small request a few seconds after the game starts.',
                      menu.start, !menu.on) +
               option('wsThemes', 'Update themes automatically', 'New versions of Workshop themes install themselves.',
                      menu.themes, !(menu.on && menu.start)) +
               option('autoAddons', 'Update addons automatically',
                      'Addons are programs, so they wait for you unless this is on. Addons added from files aren\'t affected.',
                      undefined, !(menu.on && menu.start)) :
               '<div class="h" style="display:flex;gap:16px;align-items:flex-start"><p class="muted" style="font-size:13.5px">' +
                   switchSummary() + '</p>' + btn('wsswitches', 'Change', 'link') + '</div>');
    }
    panel('Options', ui, nav('review', 'Next', solo && !plugins.size && !picked.size, 'Add an addon or a theme to continue.'));
    if (!solo) {
      for (const id of ['updates', 'autoAddons']) if ($(id)) $(id).indeterminate = setting(id) === null
    }
    return
  }
  if (screen === 'review') {
    const a = selected(), block = a.some(isBad), remove = action === 'remove', v = taskVerb();
    const settings = !remove && action !== 'addons';
    const mixed = settings && (setting('updates') === null || setting('autoAddons') === null);
    let b = heading(
        block ? 'Check these emulators' : 'Ready to ' + (action === 'addons' ? 'add' : v.toLowerCase()),
        block ? 'Sort out the warning, or skip that emulator, to continue.' :
            'The installer will change ' + a.length + ' emulator' + (a.length === 1 ? '' : 's') +
                ' and back up any file it replaces. In this preview, nothing is written.');
    b += '<div class="lines reviewList boxed">' +
        a.map(
             t => line(
                 targetLabel(t, plan(t)) + (mixed ? '<div class="muted">' +
                     updateSummary(preferences(t)) + '</div>' : ''),
                 btn('files:' + targets.indexOf(t), 'Details', 'link'), isBad(t) ? 'warn' : 'circle',
                 isBad(t) ? 'amber' : 'ok'))
            .join('') +
        '</div>';
    if (block)
      b +=
          a.filter(isBad)
              .map(
                  t => info(
                      '<strong>' + t.n + '</strong> · ' +
                          (t.running    ? 'The game is running. Close it before continuing.' :
                               t.locked ? 'The folder is read-only. Check access or choose another folder.' :
                                          'Another loader already uses xinput1_4.dll. Review the conflict.') +
                          '<br>' + btn('resolve:' + targets.indexOf(t), 'Sort this out', 'link'),
                      'warn'))
              .join('');
    else
      b +=
          '<div class="checks">' +
          [
            'Game closed', 'Folders writable',
            a.some(t => t.consent) ? 'Loader backup agreed' : 'No loader conflicts'
          ].map(s => '<span>' + ic('check', 'ok') + s + '</span>')
              .join('') +
          '</div>' +
          info(
              remove ?
                  'Keep saves, settings, themes, bookmarks and addons. Restore backed-up loaders where available. Shared ViceHook files stay in place.' :
                  action === 'addons' ?
                  'Keep existing Kerosene, ViceHook and settings. Only the selected addon files will change.' :
                  'With ViceHook. Replaced files are backed up and your saves stay.' +
                      (mixed ? '' : '<br>' + updateSummary(preferences(a[0])) + '.'));
    if (plugins.size || picked.size)
      b += section('Addons and themes') + [...picked].map(id => shopItem(id)).map(s => '<p style="margin-bottom:4px"><strong>' +
          s.name + '</strong> <span class="muted">Workshop ' + s.type + ' ' + s.v + '</span></p>').join('') + [...plugins].map(i => '<p style="margin-bottom:4px"><strong>' + sample[i] +
          '</strong> <span class="muted">' + (isTheme(i) ? (wear === i ? 'Theme, and Kerosene starts in it' : 'Theme') :
          'Addon') + '</span></p>').join('') +
          (needsTrust() ? '<label class="agree"><input type="checkbox" id="trust" ' + (trust ? 'checked' : '') +
          '>I trust these addons. They run as programs inside the game, with my Windows account\'s access.</label>' : '');
    panel('Review', b, nav('confirm', action === 'addons' ? 'Add to Kerosene' : v, block || (needsTrust() && !trust),
        block ? 'Sort out the warning first.' : 'Tick the box above to continue.'));
    return
  }
  if (screen === 'workshop') {
    const list = shop.filter(s => s.type === wsTab);
    panel(
        'Workshop',
        heading('Workshop',
                'Themes and addons from kerosene.gg. The Kerosene team checks each release, and it\'s scanned for viruses, before it\'s listed here.') +
            '<div class="wsbar"><div class="tabs" style="margin:0">' +
            ['theme', 'addon'].map(t => btn('wstab:' + t, (t === 'theme' ? 'Themes ' : 'Addons ') +
                shop.filter(s => s.type === t).length, wsTab === t ? 'active' : '')).join('') +
            btn('wsstaff', 'Staff picks', wsStaff ? 'active' : '') +
            '</div></div><input type="text" id="wsq" placeholder="Search names, authors and tags" aria-label="Search the Workshop" value="' +
            esc(wsQuery) + '"><div class="cards" id="cards">' + cards() + '</div>',
        btn('cancel', 'Cancel') + space + btn('back', 'Back', 'secondary') + btn('wsdone', 'Done', 'primary'));
    return
  }
  if (screen === 'progress') {
    renderProgress();
    return
  }
  if (screen === 'failed') {
    panel(
        'Rolled back',
        heading(
                'Changes rolled back',
                rollback === 'cancel' ?
                    'You cancelled. The previous state of each selected folder has been restored.' :
                    'File verification failed for ' + done.at(-1).n +
                        '. The installer restored the previous state of each selected folder.') +
            info(
                'No changes were kept. You can retry the same selection or go back and change the locations.',
                'success') +
            '<p style="margin-top:10px">' + btn('log', 'View details', 'link') + '</p>',
        nav('retry', 'Retry'));
    return
  }
  if (screen === 'finish') {
    const removed = action === 'remove';
    panel(
        'Preview complete',
        heading(
                removed                 ? 'Kerosene removed' :
                    action === 'addons' ? 'Added to Kerosene' :
                    done.every(t => t.kind === 'Repair') ? 'Kerosene is repaired' :
                    done.every(t => t.kind === 'Update') ? 'Kerosene is up to date' :
                                              'Kerosene is ready',
                removed ?
                    'Your settings, saves, addons and themes stay in each mods folder. In this preview, nothing changed.' :
                    'Start the game as usual. In story mode, press the key beside your emulator to open the menu.') +
            '<div class="lines boxed">' +
            done.map(
                    t => line(
                        targetLabel(t, t.outcome),
                        removed ? '' : '<span class="key">' + key(t.n) + '</span>'))
                .join('') +
            '</div>' +
            (removed ?
                 '' :
                 '<div class="controller">On a controller, press <span class="key">RB</span> and ' +
                     '<span class="key">D-pad left</span> together (Xbox), or <span class="key">R1</span> and ' +
                     '<span class="key">Left</span> (PlayStation).</div>') +
            (wear !== null && plugins.has(wear) ?
                 info('Kerosene starts in the theme Neon Nights. Change it any time in Settings > Appearance.', 'success') : '') +
            '<div style="display:flex;gap:20px;margin-top:12px">' + btn('log', 'View report', 'link') +
            (!removed ? btn('controls', 'All menu keys', 'link') : '') + '</div>',
        btn('home', installed().length ? 'Manage Kerosene' : 'New install') + space +
            btn('finish', 'Close', 'primary'));
    return
  }
  if (screen === 'closed') {
    panel(
        'Preview',
        heading(
            'Installer closed',
            'The preview keeps your simulated changes until you reset it or reload this page.') +
            '<div class="stack">' +
            row('home', 'reset', 'Reopen the installer',
                installed().length ? 'Manage the copies you just configured.' :
                                     'Return to the start of the wizard.') +
            row('scenarios', 'sliders', 'Try another scenario',
                'See how the installer handles different situations.') +
            '</div>',
        space + btn('reset', 'Reset preview', 'secondary'));
    return
  }
}
