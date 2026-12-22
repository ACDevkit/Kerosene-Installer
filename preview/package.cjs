const fs = require('node:fs'), path = require('node:path'), sharp = require('sharp');
const root = path.resolve(__dirname, '..');
const out = path.join(root, 'dist');
const get = (file, dir = __dirname) => fs.readFileSync(path.join(dir, file), 'utf8');

// The rail's moving wall: real panels of the in-game menu, cut from the repository's showcase art (left, top, width,
// height in the source) and sized for the rail at twice its width, so they stay sharp at 200% scaling.
// See docs/DESIGN.md, "The rail's moving wall".
const PANEL_WIDTH = 300;
const PANELS = [
  ['main', 'kerosene-menu-showcase.png', 70, 68, 1278, 2003], ['search', 'kerosene-menu-showcase.png', 1402, 68, 727, 958],
  ['favorites', 'kerosene-menu-showcase.png', 2184, 68, 727, 975], ['weapons', 'kerosene-menu-showcase.png', 1402, 1097, 727, 973],
  ['spawner', 'kerosene-menu-showcase.png', 2184, 1097, 727, 973], ['sports', 'kerosene-vehicles-weapons.png', 126, 330, 720, 962],
  ['car', 'kerosene-vehicles-weapons.png', 867, 470, 750, 376], ['duke', 'kerosene-vehicles-weapons.png', 1797, 330, 720, 962],
  ['about', 'kerosene-vehicles-weapons.png', 2546, 330, 720, 962],
];
// The two columns, each a loop: the same order the desktop rail uses (src/Window.cs).
const COLUMNS = [['main', 'car', 'favorites', 'about', 'weapons'], ['search', 'sports', 'duke', 'spawner']];

(async () => {
  fs.mkdirSync(out, {recursive: true});
  const icon = await sharp(path.join(root, 'art/kerosene-icon-transparent-trimmed.png'))
                   .resize(64, 64, {fit: 'contain', background: '#00000000'})
                   .png()
                   .toBuffer();
  const header = Buffer.alloc(22);
  header.writeUInt16LE(1, 2);
  header.writeUInt16LE(1, 4);
  header[6] = header[7] = 64;
  header.writeUInt16LE(1, 10);
  header.writeUInt16LE(32, 12);
  header.writeUInt32LE(icon.length, 14);
  header.writeUInt32LE(22, 18);
  fs.writeFileSync(path.join(out, 'app.ico'), Buffer.concat([header, icon]));
  fs.writeFileSync(path.join(out, 'icon.png'), icon);
  const panels = {};
  for (const [name, file, left, top, width, height] of PANELS) {
    const png = await sharp(path.join(root, 'art', file)).extract({left, top, width, height}).resize(PANEL_WIDTH).png().toBuffer();
    fs.writeFileSync(path.join(out, 'panel-' + name + '.png'), png);
    panels[name] = png.toString('base64');
  }
  const vars = {
    ICON: icon.toString('base64'),
    LOGO: fs.readFileSync(path.join(root, 'art/logo.png')).toString('base64'),
    STYLE: get('style.css'),
    WALL: COLUMNS.map((col, i) => '<div class="wall-col c' + i + '">' +
        [...col, ...col].map(n => '<img alt="" src="data:image/png;base64,' + panels[n] + '">').join('') + '</div>').join(''),
    // The installer's own version comes from the Windows app, so the two can't disagree.
    APP: 'const setupVersion = ' + JSON.stringify(get('../src/Window.cs').match(/SetupVersion = "([^"]+)"/)[1]) + ';\n' +
        get('app.js') + '\n' + get('flow.js'),
    // The brand fonts, as the Windows app embeds them (fonts, licences in fonts/OFL.txt).
    ...Object.fromEntries([['FONT_DISPLAY', 'display-800'], ['FONT_SANS', 'sans-400'], ['FONT_SANS_SEMI', 'sans-600'],
                           ['FONT_WIDE', 'sans-wide-700'], ['FONT_MONO', 'mono-400']]
                              .map(([k, f]) => [k, fs.readFileSync(path.join(__dirname, '../fonts', f + '.woff2')).toString('base64')])),
    DOCS:
        JSON.stringify(['Kerosene-LICENSE.txt', 'ViceHook-LICENSE.txt', 'Kerosene-THIRD-PARTY.txt'].map(f => get(f, path.join(root, 'licenses')))
                           .map(t => t.replace(/\r\n/g, '\n').replace(/(?<=[^\n])\n(?=[^\n\s\-*#=|0-9(\[])/g, ' ')))
            .replaceAll('<', '\\u003c')
  };
  const html = get('shell.html').replace(/%%(\w+)%%/g, (_, k) => vars[k]);
  fs.writeFileSync(path.join(out, 'Kerosene-Installer.html'), html);
  console.log('Packaged offline preview and desktop artwork in dist');
})().catch(e => {
  console.error(e);
  process.exitCode = 1
});
