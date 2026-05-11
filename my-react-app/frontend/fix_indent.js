const fs = require('fs');
const path = 'src/pages/EditProfile/EditProfile.js';
let content = fs.readFileSync(path, 'utf8');

// Fix the "{/* Left Fields */}" that lost its indentation
content = content.replace(
  /\n\{\/\* Left Fields \*\/\}\r?\n/,
  '\n                {/* Left Fields */}\r\n'
);

fs.writeFileSync(path, content);
console.log('OK: Fixed indentation');
