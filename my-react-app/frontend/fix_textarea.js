const fs = require('fs');
let content = fs.readFileSync('src/pages/EditProfile/EditProfile.js', 'utf8');

// Find the textarea section and add rows + onInput
const searchStr = 'className="edit-profile-textarea"';
const idx = content.indexOf(searchStr);
if (idx === -1) { console.log('NOT FOUND'); process.exit(1); }

// Find the onChange line after it
const changeLine = 'onChange={(e) => e.target.value.length <= 1000 && setBio(e.target.value)}';
const changeIdx = content.indexOf(changeLine, idx);
if (changeIdx === -1) { console.log('onChange NOT FOUND'); process.exit(1); }

// Insert rows and onInput before onChange
const insertBefore = changeLine;
const insertText = 'rows={1}\r\n                           onInput={(e) => { e.target.style.height = \'auto\'; e.target.style.height = e.target.scrollHeight + \'px\'; }}\r\n                           ';

content = content.substring(0, changeIdx) + insertText + content.substring(changeIdx);
fs.writeFileSync('src/pages/EditProfile/EditProfile.js', content, 'utf8');
console.log('OK - inserted rows and onInput');
