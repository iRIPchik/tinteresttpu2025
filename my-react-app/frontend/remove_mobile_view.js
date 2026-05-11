const fs = require('fs');
const path = 'src/pages/EditProfile/EditProfile.js';
let content = fs.readFileSync(path, 'utf8');

const startMarker = '{/* Mobile View - Matches Profile Card Style */}';
const endMarker = '<div className="profile-layout edit-profile-layout">';

const startIndex = content.indexOf(startMarker);
const endIndex = content.indexOf(endMarker);

if (startIndex !== -1 && endIndex !== -1) {
    // We want to remove from startMarker up to, but not including, endMarker.
    content = content.substring(0, startIndex) + content.substring(endIndex);
    fs.writeFileSync(path, content);
    console.log('Removed mobile view block from EditProfile.js');
} else {
    console.log('Markers not found', startIndex, endIndex);
}
