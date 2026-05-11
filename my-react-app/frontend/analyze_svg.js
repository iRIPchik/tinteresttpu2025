const fs = require('fs');

function analyzeSVG(path) {
    if (!fs.existsSync(path)) return "File not found";
    const content = fs.readFileSync(path, 'utf8');
    
    // Extract text nodes with their transform/positions
    const textRegex = /<text[^>]*>([\s\S]*?)<\/text>/g;
    let match;
    const texts = [];
    while ((match = textRegex.exec(content)) !== null) {
        let node = match[0];
        let content = match[1].replace(/<[^>]+>/g, '').trim(); // Remove nested tspans
        if (!content) continue;
        
        let xMatch = node.match(/x="([^"]+)"/);
        let yMatch = node.match(/y="([^"]+)"/);
        let x = xMatch ? parseFloat(xMatch[1]) : null;
        let y = yMatch ? parseFloat(yMatch[1]) : null;
        
        // If x and y aren't directly on text, check transform
        if (x === null || y === null) {
             let transformMatch = node.match(/transform="matrix\([^)]+\s+([^ ]+)\s+([^ ]+)\)"/);
             if (transformMatch) {
                 x = parseFloat(transformMatch[1]);
                 y = parseFloat(transformMatch[2]);
             }
        }
        
        if (content && x !== null && y !== null) {
             texts.push({text: content, x: Math.round(x), y: Math.round(y)});
        }
    }
    
    // Sort by Y position to get a top-to-bottom reading order
    texts.sort((a, b) => a.y - b.y);
    return texts.map(t => `${t.y}px: ${t.text}`).join('\n');
}

console.log('--- Profile ---');
console.log(analyzeSVG('макеты/мобилка текущий пользователь.svg'));
console.log('\n--- Edit Profile ---');
console.log(analyzeSVG('макеты/мобилка редактирование профиля.svg'));
