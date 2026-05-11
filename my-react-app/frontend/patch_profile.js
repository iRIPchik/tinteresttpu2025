const fs = require('fs');

let path = 'src/pages/Profile/Profile.js';
let content = fs.readFileSync(path, 'utf8');

// Replace isProfileVisible with isDarkTheme state
const stateOld = `const [isProfileVisible, setIsProfileVisible] = useState(false);`;
const stateNew = `  const [isDarkTheme, setIsDarkTheme] = useState(() => {\r
    const saved = localStorage.getItem('theme');\r
    if (saved) return saved === 'dark';\r
    return window.matchMedia('(prefers-color-scheme: dark)').matches;\r
  });\r\n\r\n  useEffect(() => {\r\n    const theme = isDarkTheme ? 'dark' : 'light';\r\n    document.documentElement.setAttribute('data-theme', theme);\r\n    localStorage.setItem('theme', theme);\r\n  }, [isDarkTheme]);`;

content = content.replace(stateOld, stateNew);

// Update toggle usage
content = content.replace(/isProfileVisible/g, 'isDarkTheme');
content = content.replace(/setIsProfileVisible/g, 'setIsDarkTheme');
content = content.replace(/aria-label="Переключатель видимости профиля"/g, 'aria-label="Переключатель темы"');

// Fix alignment by adding the class
content = content.replace(/className="profile-card"/g, 'className="profile-card edit-profile-card"');

fs.writeFileSync(path, content);
console.log('OK: Patched Profile.js');
