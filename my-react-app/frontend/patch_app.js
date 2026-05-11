const fs = require('fs');
const path = 'src/App.js';
let content = fs.readFileSync(path, 'utf8');

// Add theme initialization before the token check
const marker = "if (localStorage.getItem('token'))";
const idx = content.indexOf(marker);
if (idx === -1) {
  console.log('MARKER NOT FOUND');
  process.exit(1);
}

const insert = `// Apply saved theme on mount\r\n    const savedTheme = localStorage.getItem('theme');\r\n    if (savedTheme) {\r\n      document.documentElement.setAttribute('data-theme', savedTheme);\r\n    }\r\n\r\n    `;

content = content.slice(0, idx) + insert + content.slice(idx);
fs.writeFileSync(path, content);
console.log('OK: Added theme init to App.js');
