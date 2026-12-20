const fs = require('fs');
const files = ['регистрация.svg', 'основной профиль.svg', 'поиск.svg'];
const colorMap = {};

files.forEach(f => {
  try {
    const c = fs.readFileSync(f, 'utf8');
    const fillRe = /fill="(#[0-9a-fA-F]{3,8})"/g;
    let m;
    while ((m = fillRe.exec(c)) !== null) {
      const v = m[1].toLowerCase();
      colorMap[v] = (colorMap[v] || 0) + 1;
    }
    const strokeRe = /stroke="(#[0-9a-fA-F]{3,8})"/g;
    while ((m = strokeRe.exec(c)) !== null) {
      const v = 'stroke:' + m[1].toLowerCase();
      colorMap[v] = (colorMap[v] || 0) + 1;
    }
  } catch (e) {
    console.error('Error reading', f, e.message);
  }
});

Object.entries(colorMap)
  .sort((a, b) => b[1] - a[1])
  .forEach(([k, v]) => console.log(`${k} | ${v}`));
