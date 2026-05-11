const fs = require('fs');
const content = fs.readFileSync('src/pages/EditProfile/EditProfile.js', 'utf8');
const lines = content.split('\n');

let balance = 0;
let mainBalance = 0;

for (let i = 500; i < lines.length; i++) {
    const line = lines[i];
    
    // basic counting of open/close tags
    const opensDiv = (line.match(/<div(\s|>)/g) || []).length;
    const closesDiv = (line.match(/<\/div>/g) || []).length;
    
    const opensMain = (line.match(/<main(\s|>)/g) || []).length;
    const closesMain = (line.match(/<\/main>/g) || []).length;
    
    balance += (opensDiv - closesDiv);
    mainBalance += (opensMain - closesMain);
    
    if (opensDiv || closesDiv || opensMain || closesMain) {
        console.log(`${i+1}: DIV_BAL=${balance} MAIN_BAL=${mainBalance} | ${line.trim()}`);
    }
}
