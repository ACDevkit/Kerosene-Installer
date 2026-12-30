// The app's icon, made from art/ into dist/: app.ico for the EXE and icon.png for its window. Build.ps1 runs this.
const fs = require('node:fs'), path = require('node:path'), sharp = require('sharp');
const root = path.resolve(__dirname, '..');
const out = path.join(root, 'dist');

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
  console.log('Made the icon in dist');
})().catch(e => {
  console.error(e);
  process.exitCode = 1
});
