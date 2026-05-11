const fs = require('fs');

// Patch App.js
let appPath = 'src/App.js';
let appContent = fs.readFileSync(appPath, 'utf8');

const appOld = `// Apply saved theme on mount\r
    const savedTheme = localStorage.getItem('theme');\r
    if (savedTheme) {\r
      document.documentElement.setAttribute('data-theme', savedTheme);\r
    }`;

const appNew = `// Apply saved theme or system theme on mount\r
    const savedTheme = localStorage.getItem('theme');\r
    if (savedTheme) {\r
      document.documentElement.setAttribute('data-theme', savedTheme);\r
    } else {\r
      const prefersDark = window.matchMedia('(prefers-color-scheme: dark)').matches;\r
      document.documentElement.setAttribute('data-theme', prefersDark ? 'dark' : 'light');\r
    }`;

appContent = appContent.replace(appOld, appNew);
fs.writeFileSync(appPath, appContent);

// Patch EditProfile.js
let epPath = 'src/pages/EditProfile/EditProfile.js';
let epContent = fs.readFileSync(epPath, 'utf8');

const epOld = `  const [isDarkTheme, setIsDarkTheme] = useState(() => {\r
    const saved = localStorage.getItem('theme');\r
    return saved === 'dark';\r
  });`;

const epNew = `  const [isDarkTheme, setIsDarkTheme] = useState(() => {\r
    const saved = localStorage.getItem('theme');\r
    if (saved) return saved === 'dark';\r
    return window.matchMedia('(prefers-color-scheme: dark)').matches;\r
  });`;

epContent = epContent.replace(epOld, epNew);
fs.writeFileSync(epPath, epContent);

console.log('OK: Patched App.js and EditProfile.js');
